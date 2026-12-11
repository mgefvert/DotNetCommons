using System.Collections.Concurrent;
using System.Reflection;
using DotNetCommons.IO;
using DotNetCommons.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DotNetCommons.Commands;

public record AfterActionArgs(CommandAction Action, int ResultCode);
public record AfterHelpArgs(bool DetailedHelp);
public record BeforeActionArgs(CommandAction Action);
public record BeforeHelpArgs(bool DetailedHelp);

/// Provides a registry to manage and execute command actions with defined priorities and execution strategies.
public class CommandActionRegistry
{
    /// Represents the exit code indicating successful execution of a command.
    public const int ExitCodeSuccess = 0;

    /// Represents the exit code indicating that no jobs were scheduled for execution.
    public const int ExitCodeNoJobsScheduled = 255;

    /// Represents the exit code indicating a fatal error occurred during the execution of a command.
    public const int ExitCodeFatalError = 254;

    /// Represents the exit code indicating that an operation was canceled before completion.
    public const int ExitCodeOperationCanceled = 253;

    /// Represents the exit code indicating that one or more operations failed during the scheduler run.
    public const int ExitCodeOneOrMoreFailed = 252;

    /// Specifies the priority level for the first command scheduled with the Execute method.
    public const int FirstPriority = 10;

    /// Represents a high-priority level for scheduling command actions.
    public const int HighPriority = 30;

    /// Represents a medium-priority level for scheduling command actions.
    public const int MediumPriority = 50;

    /// Represents a low-priority level for scheduling command actions.
    public const int LowPriority = 70;

    /// Represents the priority for commands that are supposed to run absolutely last in the queue.
    public const int LastPriority = 99;

    private Action<AfterActionArgs>? _afterActionCallback;
    private Action<AfterHelpArgs>? _afterHelpCallback;
    private Action<BeforeActionArgs>? _beforeActionCallback;
    private Action<Invocation>? _beforeInvocation;
    private Action<BeforeHelpArgs>? _beforeHelpCallback;
    private Action<List<string>>? _preprocessCallback;
    private Type? _defaultCommand;
    private readonly ConcurrentDictionary<string, Type> _commandRegistry = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, AliasRegistration> _aliasRegistry = new(StringComparer.OrdinalIgnoreCase);
    private readonly IServiceProvider _serviceProvider;
    private readonly ICommandLineParser _commandLineParser;
    private readonly ILogger<CommandActionRegistry>? _logger;
    private readonly PriorityQueue<Invocation, int> _invocationQueue = new();

    private bool _schedulerRunning;
    private int _ctrlBreakPressed;
    private CancellationTokenSource? _cancelSource;

    private record AliasRegistration(Type Command, CommandActionAliasAttribute Attribute);

    /// Provides a registry for managing the registration, scheduling, and execution of command actions.
    /// Uses the DotNetCommons command line parser to parse arguments on the command line.
    public CommandActionRegistry(IServiceProvider serviceProvider)
        : this(serviceProvider, new DotNetCommonsCommandLineParser(), serviceProvider.GetService<ILogger<CommandActionRegistry>>())
    {
    }

    /// Provides a registry for managing the registration, scheduling, and execution of command actions.
    /// Uses a custom command line parser to parse arguments on the command line.
    public CommandActionRegistry(IServiceProvider serviceProvider, ICommandLineParser commandLineParser,
        ILogger<CommandActionRegistry>? logger)
    {
        _commandLineParser = commandLineParser;
        _logger            = logger;
        _serviceProvider   = serviceProvider;
    }

    /// <summary>
    /// Sets a callback to be executed after a command action is performed, providing information about the action and its result status.
    /// </summary>
    /// <param name="action">The callback function to be executed after a command action.</param>
    public CommandActionRegistry AfterAction(Action<AfterActionArgs> action)
    {
        _afterActionCallback = action;
        return this;
    }

    /// Sets a callback to be executed after help is displayed.
    public CommandActionRegistry AfterHelp(Action<AfterHelpArgs> action)
    {
        _afterHelpCallback = action;
        return this;
    }

    /// <summary>
    /// Sets a callback to be executed before a command action is performed, providing information about the action.
    /// </summary>
    /// <param name="action">The callback function to be executed before a command action.</param>
    public CommandActionRegistry BeforeAction(Action<BeforeActionArgs> action)
    {
        _beforeActionCallback = action;
        return this;
    }

    /// <summary>
    /// Sets a callback to be executed before a command action is created, providing meta-information about the action.
    /// This is useful for keeping track of which action is currently executed and the arguments given to it.
    /// </summary>
    /// <param name="action">The callback function to be executed before a command action is created.</param>
    public CommandActionRegistry BeforeInvocation(Action<Invocation> action)
    {
        _beforeInvocation = action;
        return this;
    }

    /// Sets a callback to be executed before help is displayed.
    public CommandActionRegistry BeforeHelp(Action<BeforeHelpArgs> action)
    {
        _beforeHelpCallback = action;
        return this;
    }

    /// Sets a callback to be executed before a command action is performed, providing information about the action.
    public CommandActionRegistry PreprocessArgs(Action<List<string>> action)
    {
        _preprocessCallback = action;
        return this;
    }

    private void CtrlCHandler(object? sender, ConsoleCancelEventArgs args)
    {
        _ctrlBreakPressed++;

        if (_ctrlBreakPressed == 1 && _cancelSource != null)
        {
            args.Cancel = true;
            using (new SetConsoleColor(ConsoleColor.Yellow))
                Console.WriteLine("Ctrl-C pressed, signaling job to abort ... press again to force exit");
            _cancelSource.Cancel();
        }
        else
            args.Cancel = false;
    }

    /// <summary>
    /// Displays detailed help information for the specified command type.
    /// </summary>
    /// <param name="command">The type of the command for which help information is to be displayed.</param>
    private void DisplayHelp(Type command)
    {
        var attr       = command.GetCustomAttribute<CommandActionAttribute>()!;
        var optionType = GetActionOptionType(command);
        var route      = GetRouteName(attr.Route);

        _beforeHelpCallback?.Invoke(new BeforeHelpArgs(true));

        Console.WriteLine(route);
        Console.WriteLine(new string('=', route.Length));

        int width;
        try
        {
            width = Console.WindowWidth;
        }
        catch
        {
            // There's no console :(
            width = 80;
        }

        if (optionType != null)
        {
            Console.WriteLine();
            _commandLineParser.DisplayHelpFor(Console.Out, optionType);
        }

        if (attr.HelpText.IsAtLeastOne())
        {
            foreach (var p in attr.HelpText.WithIndex())
            foreach (var line in TextTools.WordWrap(p.Item, width, p.IsFirst ? 0 : -2))
                Console.WriteLine(line);
        }

        _afterHelpCallback?.Invoke(new AfterHelpArgs(true));
    }

    /// <summary>
    /// Displays the help information for the provided commands, including their routes and descriptions.
    /// </summary>
    /// <param name="commands">An array of command types.</param>
    private void DisplayHelp(Type[] commands)
    {
        _beforeHelpCallback?.Invoke(new BeforeHelpArgs(false));

        var entries = commands.Select(x => x.GetCustomAttribute<CommandActionAttribute>()).ToDictionary(
            x => GetRouteName(x!.Route),
            x => x!.Description
        );
        var maxRoute = entries.Keys.Max(x => x.Length);

        foreach (var entry in entries.OrderBy(x => x.Key))
        {
            Console.WriteLine($"{entry.Key.PadRight(maxRoute)}  {entry.Value}");
        }

        _afterHelpCallback?.Invoke(new AfterHelpArgs(false));
    }

    /// <summary>
    /// Executes the registered command action based on the provided array of arguments.
    /// </summary>
    /// <param name="args">An array of strings representing the command-line arguments passed to the application.</param>
    /// <returns>
    /// An integer representing the exit code of the executed command.
    /// Typically, 0 indicates success, while non-zero values indicate errors or specific execution outcomes.
    /// </returns>
    /// <remarks>
    /// This method is designed to be the "main function" in a job framework. It executes commands, and also captures thrown exceptions,
    /// prints them on the screen, and provides a suitable return code. It also provides a CTRL-C handler that signals the job to cancel
    /// the current operation.
    /// </remarks>
    public async Task<int> Execute(IEnumerable<string> args)
    {
        if (_commandRegistry.IsEmpty())
            throw new CommandActionResolveException("No command actions are defined.");

        var arglist = args.ToList();
        _preprocessCallback?.Invoke(arglist);

        var route = ResolveRoute(arglist);

        if (route.alias is { Deprecated: true } alias)
        {
            var canonical = route.commands.Single().GetCustomAttribute<CommandActionAttribute>()!;
            var aliasName = GetRouteName(alias.Route);
            var canonicalName = GetRouteName(canonical.Route);
            if (_logger != null)
                _logger.LogWarning("Deprecated command name '{Alias}'; use '{Command}'.", aliasName, canonicalName);
            else
                Console.Error.WriteLine($"Warning: Deprecated command name '{aliasName}'; use '{canonicalName}'.");
        }

        if (route.help)
        {
            if (route.commands.IsEmpty())
                route.commands = _commandRegistry.Values.ToArray();

            if (!route.routeWasEmpty && route.commands.IsOne())
                DisplayHelp(route.commands.Single());
            else
                DisplayHelp(route.commands);

            return 1;
        }

        if (route.commands.Length == 0)
            throw new CommandActionNoCommandFoundException("No such command found.");

        if (route.commands.Length > 1)
        {
            DisplayHelp(route.commands);
            return 0;
        }

        if (_schedulerRunning)
            throw new InvalidOperationException("Scheduler is already running");

        _schedulerRunning = true;
        _cancelSource     = new CancellationTokenSource();
        _ctrlBreakPressed = 0;
        try
        {
            Schedule(FirstPriority, true, route.commands.Single(), route.remaining);

            _cancelSource = new CancellationTokenSource();
            Console.CancelKeyPress += CtrlCHandler;

            return await ExecuteScheduler(_cancelSource.Token);
        }
        catch (OperationCanceledException e)
        {
            LogError(e, $"An exception of type {e.GetType().Name} was thrown.");
            return ExitCodeOperationCanceled;
        }
        catch (Exception e)
        {
            LogError(e, $"An exception of type {e.GetType().Name} was thrown.");
            return ExitCodeFatalError;
        }
        finally
        {
            Console.CancelKeyPress -= CtrlCHandler;
            _schedulerRunning = false;
            _cancelSource.Dispose();
        }
    }

    private void LogError(Exception exception, string message)
    {
        if (_logger != null)
            _logger.LogError(exception, message);
        else
        {
            using (new SetConsoleColor(ConsoleColor.Red))
                Console.WriteLine($"{message}: {exception.Message}");
        }
    }

    /// Executes a command action based on the provided invocation, handling pre-action and post-action callbacks.
    private async Task<int> ExecuteCommand(Invocation invocation, CancellationToken ct, IServiceProvider globalScope)
    {
        // Create a new scope specific for this run
        using var currentScope = _serviceProvider.CreateScope();

        // Try-catch block for initialization exceptions
        CommandAction command;
        try
        {
            // Call the before action creation handler
            _beforeInvocation?.Invoke(invocation);

            // Create the command objects and initialize it
            command = (CommandAction)ActivatorUtilities.CreateInstance(currentScope.ServiceProvider, invocation.Action);
            command.Registry = this;
            command.GlobalScope = globalScope;
            command.JobScope = currentScope.ServiceProvider;

            // Set the optional argument object
            var prop = invocation.Action.GetProperty(nameof(CommandAction<>.Args));
            prop?.SetValue(command, invocation.Options);

            // Ready for custom wiring up
            command.Initialize();

            // Call the before action handler
            _beforeActionCallback?.Invoke(new BeforeActionArgs(command));
        }
        catch (Exception e)
        {
            throw new CommandActionException($"{invocation.Action.Name}: {e.Message}", e);
        }

        // Try-catch block for anything that requires the after action handler to be called
        try
        {
            ct.ThrowIfCancellationRequested();
            var result = await command.ExecuteAsync(ct);
            _afterActionCallback?.Invoke(new AfterActionArgs(command, result));

            return result;
        }
        catch (OperationCanceledException)
        {
            _afterActionCallback?.Invoke(new AfterActionArgs(command, ExitCodeOperationCanceled));
            throw;
        }
        catch (Exception e)
        {
            _afterActionCallback?.Invoke(new AfterActionArgs(command, ExitCodeFatalError));
            throw new CommandActionException($"{invocation.Action.Name}: {e.Message}", e);
        }
    }

    /// <summary>
    /// Executes the scheduled commands from the invocation queue in priority order.
    /// If a command fails and its "ContinueOnError" property is set to false, execution halts.
    /// Returns the result of the last executed command or a designated exit code if no jobs are executed.
    /// </summary>
    /// <returns>
    /// The result code of the last executed command, or -1 if no commands were scheduled.
    /// </returns>
    public async Task<int> ExecuteScheduler(CancellationToken ct = default)
    {
        using var schedulerScope = _serviceProvider.CreateScope();

        var result    = ExitCodeNoJobsScheduled;
        var anyFailed = false;
        while (_invocationQueue.Count > 0 && !ct.IsCancellationRequested)
        {
            var invocation = _invocationQueue.Dequeue();
            result = await ExecuteCommand(invocation, ct, schedulerScope.ServiceProvider);
            if (result == ExitCodeSuccess)
                continue;

            anyFailed = true;
            if (!invocation.ContinueOnError)
                break;
        }

        if (result == ExitCodeSuccess && anyFailed)
            return ExitCodeOneOrMoreFailed;

        return result;
    }

    /// <summary>
    /// Retrieves the type of the options associated with a given command type.
    /// </summary>
    /// <param name="commandType">The <see cref="Type"/> of the command whose associated options type is to be resolved. This must inherit
    /// from a generic CommandAction&lt;&gt; type.</param>
    private static Type? GetActionOptionType(Type commandType)
    {
        Type? commandActionClass = commandType;
        while (commandActionClass != null)
        {
            if (commandActionClass.IsGenericType && commandActionClass.GetGenericTypeDefinition() == typeof(CommandAction<>))
                return commandActionClass.GetGenericArguments().Single();

            commandActionClass = commandActionClass.BaseType;
        }

        return null;
    }

    /// Constructs a route name by joining the elements of the provided collection, e.g. ["set", "value"] => "set value".
    private static string GetRouteName(ICollection<string> route)
    {
        return string.Join(' ', route
            .Where(r => r.IsSet())
            .Select(r => r.ToLowerInvariant()));
    }

    /// Constructs a route path by joining the elements of the provided collection with pipes, e.g. ["set", "value"] => "|set|value|".
    private static string GetRoutePath(ICollection<string> route)
    {
        var result = '|' + string.Join('|', route
                             .Where(r => r.IsSet())
                             .Select(r => r.ToLowerInvariant()))
                         + '|';

        while (result.Contains("||"))
            result = result.Replace("||", "|");

        return result;
    }

    /// Checks if a command of the specified type is scheduled in the invocation queue.
    public bool IsCommandScheduled(Type type)
    {
        return _invocationQueue.UnorderedItems.Any(x => x.Element.Action == type);
    }

    /// Checks if a command of the specified type is scheduled in the invocation queue.
    public bool IsCommandScheduled<TCommand>()
        where TCommand : CommandAction
    {
        return _invocationQueue.UnorderedItems.Any(x => x.Element.Action == typeof(TCommand));
    }

    /// <summary>
    /// Resolves the command actions based on the provided arguments, determines if help is requested,
    /// and returns the matching command types along with any remaining arguments.
    /// </summary>
    /// <param name="args">An array of arguments provided for command resolution.</param>
    public (Type[] commands, bool help, bool routeWasEmpty, string[] remaining) Resolve(ICollection<string> args)
    {
        var result = ResolveRoute(args);
        return (result.commands, result.help, result.routeWasEmpty, result.remaining);
    }

    private (Type[] commands, bool help, bool routeWasEmpty, string[] remaining, CommandActionAliasAttribute? alias)
        ResolveRoute(ICollection<string> args)
    {
        if (_commandRegistry.IsEmpty())
            throw new CommandActionResolveException("No command actions are defined.");

        var route     = args.TakeWhile(x => !x.StartsWith('/') && !x.StartsWith('-')).ToList();
        var remaining = args.Skip(route.Count).ToArray();
        var help      = route.IsEmpty() && _defaultCommand == null;

        // --help, -? and /? request help anywhere before the end-of-options marker (--).
        var optionEnd = Array.IndexOf(remaining, "--");
        var options   = optionEnd < 0 ? remaining : remaining[..optionEnd];
        if (options.Any(IsHelpFlag))
        {
            help      = true;
            remaining = remaining.Where((x, i) => (optionEnd >= 0 && i >= optionEnd) || !IsHelpFlag(x)).ToArray();
        }

        if (route.IsAtLeastOne() && route.First() == "help")
        {
            route.ExtractFirst();
            help = true;
        }

        if (route.IsAtLeastOne() && route.Last() == "help")
        {
            route.ExtractLast();
            help = true;
        }

        if (!help && route.IsEmpty() && _defaultCommand != null)
            return ([_defaultCommand], false, false, remaining, null);

        var search = GetRoutePath(route);

        // Hidden aliases only match complete routes, so they do not affect command-group discovery.
        if (_aliasRegistry.TryGetValue(search, out var alias))
            return ([alias.Command], help, false, remaining, alias.Attribute);

        var types = _commandRegistry
            .Where(x => x.Key.StartsWith(search, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Value)
            .ToArray();

        return (types, help, route.IsEmpty(), remaining, null);
    }

    private static bool IsHelpFlag(string arg) => arg is "--help" or "-?" or "/?";

    private void Register(Type commandClass, CommandActionAttribute attribute)
    {
        RegisterRoute(commandClass, attribute.Route);
        foreach (var alias in commandClass.GetCustomAttributes<CommandActionAliasAttribute>())
            RegisterRoute(commandClass, alias.Route, alias);
    }

    private void RegisterRoute(Type commandClass, string[] route, CommandActionAliasAttribute? alias = null)
    {
        var path = GetRoutePath(route);
        if (path == "|")
            throw new CommandActionInitializationException(commandClass, "CommandAction must provide a valid route.");

        if (_commandRegistry.ContainsKey(path) || _aliasRegistry.ContainsKey(path))
            throw new CommandActionInitializationException(commandClass,
                "A command with the same route is already defined.");

        var added = alias == null
            ? _commandRegistry.TryAdd(path, commandClass)
            : _aliasRegistry.TryAdd(path, new AliasRegistration(commandClass, alias));
        if (!added)
            throw new CommandActionInitializationException(commandClass,
                "A command with the same route is already defined.");
    }

    /// <summary>
    /// Registers the specified assemblies by scanning for classes that implement CommandAction and are decorated with the
    /// CommandActionAttribute. These identified command actions are added to the command registry for execution.
    /// </summary>
    /// <param name="assemblies">An array of assemblies to scan for command action classes to register.</param>
    public CommandActionRegistry RegisterAssemblies(params Assembly[] assemblies)
    {
        foreach (var assembly in assemblies)
        {
            var commandClasses = assembly.GetTypes()
                .Where(t => t.IsClass && t.IsAssignableTo(typeof(CommandAction)))
                .ToArray();

            foreach (var commandClass in commandClasses)
            {
                var attr = commandClass.GetCustomAttribute<CommandActionAttribute>();
                if (attr != null)
                    Register(commandClass, attr);
            }
        }

        ValidateRoutes();

        return this;
    }

    public void RegisterCommand(params Type[] types)
    {
        foreach (var type in types)
        {
            if (!type.IsClass || !type.IsAssignableTo(typeof(CommandAction)))
                throw new ArgumentException($"Class {type.Name} must be a class and implement CommandAction");

            var attr = type.GetCustomAttribute<CommandActionAttribute>();
            if (attr == null)
                throw new ArgumentException($"Class {type.Name} must be decorated with [CommandAction]");

            Register(type, attr);
        }

        ValidateRoutes();
    }

    /// Registers all command actions from the calling assembly by scanning for classes that implement CommandAction and are decorated
    /// with the CommandActionAttribute. The identified command actions are automatically added to the command registry.
    public CommandActionRegistry RegisterThis()
    {
        return RegisterAssemblies(Assembly.GetCallingAssembly());
    }

    public static async Task<int> RunAsync(string[] args, Action<IServiceCollection>? configureServices = null)
    {
        try
        {
            var services = new ServiceCollection();
            configureServices?.Invoke(services);
            var provider = services.BuildServiceProvider();

            var assembly = Assembly.GetEntryAssembly() ?? throw new InvalidOperationException("Entry assembly not found.");

            var registry = new CommandActionRegistry(provider);
            registry.RegisterAssemblies(assembly);
            return await registry.Execute(args);
        }
        catch (Exception ex)
        {
            using (new SetConsoleColor(ConsoleColor.Red))
                Console.WriteLine(ex.GetDetailedInformation(false));

            return 1;
        }
    }

    /// <summary>
    /// Schedules a command action for execution with the specified priority, error handling behavior, command type,
    /// and command-line arguments.
    /// </summary>
    /// <param name="priority">The priority level of the command action in the execution queue. Lower values indicate earlier execution
    /// in the priority queue.</param>
    /// <param name="continueOnError">Indicates whether subsequent actions should continue executing if an error occurs</param>
    /// <param name="type">The command action to execute.</param>
    /// <param name="args">Optional arguments that the command action requires.</param>
    public CommandActionRegistry Schedule(int priority, bool continueOnError, Type type, string[] args)
    {
        if (!type.IsAssignableTo(typeof(CommandAction)))
            throw new CommandActionInitializationException(type, "Type must inherit from CommandAction.");

        var argsType = GetActionOptionType(type);
        if (argsType == null)
            _invocationQueue.Enqueue(new Invocation(type, null, continueOnError), priority);
        else
        {
            var options = _commandLineParser.Parse(argsType, args);
            _invocationQueue.Enqueue(new Invocation(type, options, continueOnError), priority);
        }

        return this;
    }

    /// <summary>
    /// Schedules a command action for execution with the specified priority and error handling behavior. The command is supposed to be
    /// a CommandAction that does not accept an argument object.
    /// </summary>
    /// <param name="priority">The priority level of the command action in the execution queue. Lower values indicate earlier execution
    /// in the priority queue.</param>
    /// <param name="continueOnError">Indicates whether subsequent actions should continue executing if an error occurs</param>
    public CommandActionRegistry Schedule<TCommand>(int priority = MediumPriority, bool continueOnError = false)
        where TCommand : CommandAction
    {
        var argsType = GetActionOptionType(typeof(TCommand));
        if (argsType != null)
            throw new CommandActionException($"Command action {typeof(TCommand).Name} needs an argument object of type {argsType.Name}.");

        _invocationQueue.Enqueue(new Invocation(typeof(TCommand), null, continueOnError), priority);
        return this;
    }

    /// <summary>
    /// Schedules a command action for execution with the specified priority and error handling behavior. The command is supposed to be
    /// a CommandAction&lt;TArgs&gt; that does requires a specific argument object.
    /// </summary>
    /// <param name="priority">The priority level of the command action in the execution queue. Lower values indicate earlier execution
    /// in the priority queue.</param>
    /// <param name="continueOnError">Indicates whether subsequent actions should continue executing if an error occurs</param>
    /// <param name="args">An argument object to pass to the command action.</param>
    public CommandActionRegistry Schedule<TCommand, TArgs>(int priority, bool continueOnError, TArgs args)
        where TCommand : CommandAction<TArgs>
        where TArgs : class, new()
    {
        _invocationQueue.Enqueue(new Invocation(typeof(TCommand), args, continueOnError), priority);
        return this;
    }

    public CommandActionRegistry SetDefaultCommand(Type? defaultCommand)
    {
        if (defaultCommand == null)
            return this;

        if (!defaultCommand.IsAssignableTo(typeof(CommandAction)))
            throw new CommandActionInitializationException(defaultCommand, "Type must inherit from CommandAction.");

        _defaultCommand = defaultCommand;
        return this;
    }

    /// <summary>
    /// Attempts to schedule a command action with the specified priority and arguments.
    /// If the command is already scheduled (even with a different priority), it will not be scheduled again.
    /// </summary>
    /// <param name="priority">The priority level of the command, where lower numbers indicate higher priority.</param>
    /// <param name="continueOnError">Indicates whether the execution should continue if the command fails.</param>
    /// <param name="type">The type of the command action to schedule.</param>
    /// <param name="args">An array of arguments to pass to the command action.</param>
    /// <returns>Returns true if the command is successfully scheduled; otherwise, false if a command of the same type is already scheduled.</returns>
    public bool TrySchedule(int priority, bool continueOnError, Type type, string[] args)
    {
        if (IsCommandScheduled(type))
            return false;

        Schedule(priority, continueOnError, type, args);
        return true;
    }

    /// <summary>
    /// Attempts to schedule a command action with the specified priority and arguments.
    /// If the command is already scheduled (even with a different priority), it will not be scheduled again.
    /// </summary>
    /// <param name="priority">The priority level of the command, where lower numbers indicate higher priority.</param>
    /// <param name="continueOnError">Indicates whether the execution should continue if the command fails.</param>
    /// <returns>Returns true if the command is successfully scheduled; otherwise, false if a command of the same type is already scheduled.</returns>
    public bool TrySchedule<TCommand>(int priority, bool continueOnError)
        where TCommand : CommandAction
    {
        if (IsCommandScheduled(typeof(TCommand)))
            return false;

        Schedule<TCommand>(priority, continueOnError);
        return true;
    }

    /// <summary>
    /// Attempts to schedule a command action with the specified priority and arguments.
    /// If the command is already scheduled (even with a different priority), it will not be scheduled again.
    /// </summary>
    /// <param name="priority">The priority level of the command, where lower numbers indicate higher priority.</param>
    /// <param name="continueOnError">Indicates whether the execution should continue if the command fails.</param>
    /// <param name="args">The argument options to pass to the command action.</param>
    /// <returns>Returns true if the command is successfully scheduled; otherwise, false if a command of the same type is already scheduled.</returns>
    public bool TrySchedule<TCommand, TArgs>(int priority, bool continueOnError, TArgs args)
        where TCommand : CommandAction<TArgs>
        where TArgs : class, new()
    {
        if (IsCommandScheduled(typeof(TCommand)))
            return false;

        Schedule<TCommand, TArgs>(priority, continueOnError, args);
        return true;
    }

    private void ValidateRoutes()
    {
        var routes = _commandRegistry
            .Concat(_aliasRegistry.Select(x => new KeyValuePair<string, Type>(x.Key, x.Value.Command)))
            .ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);

        foreach (var (route, command) in routes)
        {
            foreach (var parentRoute in GetParentRoutePaths(route))
            {
                if (!routes.TryGetValue(parentRoute, out var parentCommand))
                    continue;

                throw new CommandActionResolveException(
                    $"Route conflict detected: Command '{parentCommand.Name}' with route '{GetRouteName(GetRouteFromPath(parentRoute))}' " +
                    $"conflicts with command '{command.Name}' with route '{GetRouteName(GetRouteFromPath(route))}'. " +
                    $"One route cannot be a prefix of another route.");
            }
        }

        return;

        static IEnumerable<string> GetParentRoutePaths(string routePath)
        {
            for (var index = 1; index < routePath.Length - 1; index++)
            {
                if (routePath[index] == '|')
                    yield return routePath[..(index + 1)];
            }
        }

        static string[] GetRouteFromPath(string path)
        {
            return path.Split('|', StringSplitOptions.RemoveEmptyEntries);
        }
    }
}