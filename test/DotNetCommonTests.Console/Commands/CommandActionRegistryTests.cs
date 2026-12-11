using DotNetCommons.Commands;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace DotNetCommonTests.Console.Commands;

[TestClass]
public class CommandActionRegistryTests
{
    private ServiceProvider _serviceProvider = null!;
    private CommandActionRegistry _registry = null!;
    private TestReporter _testReporter = null!;

    [TestInitialize]
    public void Setup()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TestReporter>();
        _serviceProvider = services.BuildServiceProvider();

        _registry = new CommandActionRegistry(_serviceProvider);
        _registry.RegisterCommand(typeof(CommandOne), typeof(CommandTwo), typeof(CommandTest));

        _testReporter = _serviceProvider.GetRequiredService<TestReporter>();
    }

    [TestMethod]
    public void Resolve_GlobalHelp()
    {
        var result = _registry.Resolve(["help"]);
        result.help.Should().BeTrue();
        result.commands.Length.Should().Be(3);
        result.remaining.Should().BeEmpty();
    }

    [TestMethod]
    public void Resolve_InvalidCommands()
    {
        var result = _registry.Resolve(["foobar"]);
        result.help.Should().BeFalse();
        result.commands.Should().BeEmpty();
        result.remaining.Should().BeEmpty();
    }

    [TestMethod]
    public void Resolve_WithValidCommands_ReturnsCorrectTypes()
    {
        var result = _registry.Resolve(["command", "one"]);
        result.help.Should().BeFalse();
        result.commands.Should().BeEquivalentTo([typeof(CommandOne)]);
        result.remaining.Should().BeEmpty();

        result = _registry.Resolve(["command", "two", "-v", "1"]);
        result.help.Should().BeFalse();
        result.commands.Should().BeEquivalentTo([typeof(CommandTwo)]);
        result.remaining.Should().BeEquivalentTo("-v", "1");

        result = _registry.Resolve(["command"]);
        result.help.Should().BeFalse();
        result.commands.Should().BeEquivalentTo([typeof(CommandOne), typeof(CommandTwo)]);
        result.remaining.Should().BeEmpty();

        result = _registry.Resolve(["test"]);
        result.help.Should().BeFalse();
        result.commands.Should().BeEquivalentTo([typeof(CommandTest)]);
        result.remaining.Should().BeEmpty();
    }

    [TestMethod]
    public void Resolve_WithHelp()
    {
        var result = _registry.Resolve(["help", "command", "one"]);
        result.help.Should().BeTrue();
        result.commands.Should().BeEquivalentTo([typeof(CommandOne)]);
        result.remaining.Should().BeEmpty();

        result = _registry.Resolve(["help", "command"]);
        result.help.Should().BeTrue();
        result.commands.Should().BeEquivalentTo([typeof(CommandOne), typeof(CommandTwo)]);
        result.remaining.Should().BeEmpty();

        result = _registry.Resolve(["test", "help"]);
        result.help.Should().BeTrue();
        result.commands.Should().BeEquivalentTo([typeof(CommandTest)]);
        result.remaining.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--help")]
    [DataRow("-?")]
    [DataRow("/?")]
    public void Resolve_WithHelpFlag(string flag)
    {
        var result = _registry.Resolve(["command", "one", flag]);
        result.help.Should().BeTrue();
        result.commands.Should().BeEquivalentTo([typeof(CommandOne)]);
        result.remaining.Should().BeEmpty();

        result = _registry.Resolve(["command", flag]);
        result.help.Should().BeTrue();
        result.commands.Should().BeEquivalentTo([typeof(CommandOne), typeof(CommandTwo)]);

        result = _registry.Resolve([flag]);
        result.help.Should().BeTrue();
        result.routeWasEmpty.Should().BeTrue();
    }

    [TestMethod]
    public void Resolve_HelpFlag_KeepsOtherOptions()
    {
        var result = _registry.Resolve(["test", "-v", "--help", "7"]);
        result.help.Should().BeTrue();
        result.remaining.Should().Equal("-v", "7");
    }

    [TestMethod]
    public void Resolve_HelpFlag_AfterEndOfOptions_IsNotHelp()
    {
        var result = _registry.Resolve(["test", "--", "--help"]);
        result.help.Should().BeFalse();
        result.remaining.Should().Equal("--", "--help");
    }

    [TestMethod]
    public async Task Execute_CommandOne_Successful()
    {
        var result = await _registry.Execute(["command", "one"]);
        result.Should().Be(0);
        _testReporter.Text.Should().Be("CommandOne");
    }

    [TestMethod]
    public async Task Execute_CommandTest_Successful()
    {
        var result = await _registry.Execute(["test"]);
        result.Should().Be(0);
        _testReporter.Text.Should().Be("CommandTest;CommandOne;CommandTwo:0");
    }

    [TestMethod]
    public async Task Execute_CommandTest_JobAlreadyScheduled()
    {
        _registry.Schedule<CommandTest>(10, true);
        _registry.Schedule<CommandOne>(99, true);

        var result = await _registry.ExecuteScheduler();
        result.Should().Be(0);
        _testReporter.Text.Should().Be("CommandTest;CommandTwo:0;CommandOne");
    }

    [TestMethod]
    public async Task Execute_CommandTest_BreaksOnErrorIfNoContinueSet()
    {
        _registry.Schedule<CommandTest>(10, true);
        _registry.Schedule<CommandTwo, ReturnValueArgs>(60, false, new ReturnValueArgs(1));

        var result = await _registry.ExecuteScheduler();
        result.Should().Be(1);
        _testReporter.Text.Should().Be("CommandTest;CommandTwo:1");
    }

    [TestMethod]
    public async Task Execute_CommandTest_DoesNotBreakOnErrorIfContinue()
    {
        _registry.Schedule<CommandTest>(10, true);
        _registry.Schedule<CommandTwo, ReturnValueArgs>(60, true, new ReturnValueArgs(1));

        var result = await _registry.ExecuteScheduler();
        result.Should().Be(CommandActionRegistry.ExitCodeOneOrMoreFailed);
        _testReporter.Text.Should().Be("CommandTest;CommandTwo:1;CommandOne");
    }

    [TestMethod]
    public async Task Execute_MultipleScheduled_OneOrMoreFailed()
    {
        _registry.Schedule<CommandTwo, ReturnValueArgs>(10, true, new ReturnValueArgs(1));
        _registry.Schedule<CommandOne>(20, true);
        _registry.Schedule<CommandTest>(30, true);

        var result = await _registry.ExecuteScheduler();
        result.Should().Be(CommandActionRegistry.ExitCodeOneOrMoreFailed);
    }
}