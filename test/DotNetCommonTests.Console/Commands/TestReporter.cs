namespace DotNetCommonTests.Console.Commands;

public class TestReporter : List<string>
{
    public string Text => string.Join(";", this);
}
