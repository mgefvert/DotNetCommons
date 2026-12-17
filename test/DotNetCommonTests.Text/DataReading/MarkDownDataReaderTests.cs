using System.Text;
using DotNetCommons.Temporal;
using DotNetCommons.Text.DataReading;
using FluentAssertions;

namespace DotNetCommonTests.Text.DataReading;

[TestClass]
public class MarkDownDataReaderTests
{
    private static readonly DateTime UtcNow = new(2026, 12, 16, 12, 30, 0, DateTimeKind.Utc);

    [TestMethod]
    public void Fetch_BindsTheSharedMarkdownDocument()
    {
        var reader = new MarkDownDataReader(new FakeTimeProvider(UtcNow));
        using var stream = OpenFixture("AccountsAndOrganizations");

        reader.Load(stream);

        Assert.IsTrue(stream.CanRead);
        var accounts = reader.Fetch<AccountRow>("accounts");
        accounts.Select(row => (row.AccountId, row.Username, row.FirstName, row.LastName))
            .Should().Equal((1, "admin", "John", "Smith"), (2, "jdoe", "Jane", "Doe"));
        accounts.Should().AllSatisfy(row =>
        {
            row.RecordType.Should().Be(0);
            row.SecurityClassId.Should().Be(0);
            row.LastLogin.Should().BeNull();
            row.Created.Should().Be(UtcNow);
            row.Created.Kind.Should().Be(DateTimeKind.Utc);
        });

        var organizations = reader.Fetch<OrganizationRow>("Organizations");
        organizations.Select(row => (row.OrganizationId, row.Name))
            .Should().Equal((1, "Contoso"), (2, "Northwind"));
        organizations.Should().AllSatisfy(row =>
        {
            row.RecordType.Should().Be(0);
            row.Active.Should().BeTrue();
        });
        reader.Fetch<AccountRow>("General").Should().BeEmpty();
        reader.Fetch<AccountRow>("Missing").Should().BeEmpty();
    }

    [TestMethod]
    public void Fetch_UsesTheClrTypeNameAndInvariantConversions()
    {
        var clock = new FakeTimeProvider(UtcNow);
        var reader = new MarkDownDataReader(clock);
        using var stream = OpenFixture("Banking");
        reader.Load(stream);

        var accounts = reader.Fetch<Account>();
        accounts.Should().HaveCount(7);
        accounts[0].AccountId.Should().Be(-1);
        accounts[0].AccountType.Should().Be(AccountType.Checking);
        accounts[0].Balance.Should().Be(3509.20m);
        accounts[0].BalanceDate.Should().Be(DateOnly.FromDateTime(clock.GetLocalNow().Date));

        var customers = reader.Fetch<Customer>();
        customers.Should().HaveCount(2);
        customers[0].CompanyName.Should().BeNull();
        customers[0].Country.Should().Be("US");
    }

    [TestMethod]
    public void LoadFromFile_AppliesTransitiveDefaultsBeforeRowOverrides()
    {
        const string markdown = """
                                # Customer

                                ```
                                @InheritsFrom = parent
                                State = NY
                                Id = overridden by rows
                                ```

                                | Id | FirstName | State | Email |
                                |----|-----------|-------|-------|
                                | 1  | Alice     |       | alice@example.com |
                                | 2  | Bob       | @null |

                                # Parent

                                ```
                                @InheritsFrom = Base
                                State = CA
                                Country =
                                ```

                                # Base

                                ```
                                Country = US
                                Email = @null
                                ```
                                """;

        var fileName = Path.GetTempFileName();
        try
        {
            File.WriteAllText(fileName, markdown);
            var reader = new MarkDownDataReader();
            reader.Load(fileName);

            var customers = reader.Fetch<Customer>();
            customers.Should().HaveCount(2);
            customers[0].Id.Should().Be(1);
            customers[0].State.Should().Be("NY");
            customers[0].Email.Should().Be("alice@example.com");
            customers[0].Country.Should().Be("US");
            customers[1].State.Should().BeNull();
            customers[1].Email.Should().BeNull();
            customers[1].Country.Should().Be("US");
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [TestMethod]
    public void Fetch_ExpandsBuiltInMacrosAtFetchTime()
    {
        const string markdown = """
                                # MacroRecord
                                | Id    | LocalNow | UtcNow  | Today   | EmptyText |
                                |-------|----------|---------|---------|-----------|
                                | @uuid | @now     | @utcnow | @today  | @empty    |
                                """;

        var clock = new FakeTimeProvider(UtcNow);
        var reader = new MarkDownDataReader(clock);
        LoadText(reader, markdown);

        var first = reader.Fetch<MacroRecord>().Single();
        first.Id.Should().NotBe(Guid.Empty);
        first.LocalNow.Should().Be(clock.GetLocalNow().DateTime);
        first.UtcNow.Should().Be(UtcNow);
        first.UtcNow.Kind.Should().Be(DateTimeKind.Utc);
        first.Today.Should().Be(DateOnly.FromDateTime(clock.GetLocalNow().Date));
        first.EmptyText.Should().Be(string.Empty);

        clock.AdvanceMinute();
        var second = reader.Fetch<MacroRecord>().Single();
        second.Id.Should().NotBe(first.Id);
        second.UtcNow.Should().Be(UtcNow.AddMinutes(1));
    }

    [TestMethod]
    [DataRow("# A\n```\n@InheritsFrom = Missing\n```", "Line 3: Unknown parent section")]
    [DataRow("# A\n```\n@InheritsFrom = B\n```\n# B\n```\n@InheritsFrom = A\n```", "Line 7: Inheritance cycle")]
    [DataRow("# A\n```\nValue = 1", "Line 2: Unterminated defaults block")]
    [DataRow("# A\n```\nValue\n```", "Line 3: Expected")]
    [DataRow("# A\n| Id | id |\n|---|---|\n|1|2|", "Line 2: Table columns")]
    [DataRow("# A\n| Id | Name |\n|---|\n|1|two|", "Line 3: The table header and separator")]
    [DataRow("# A\n| Id |\n|---|\n|1|two|", "Line 4: The data row")]
    public void Load_InvalidDocumentReportsTheLineAndKeepsPriorData(string document, string message)
    {
        var reader = new MarkDownDataReader();
        LoadText(reader, "# Customer\n| Id |\n|---|\n|1|");

        var error = Assert.ThrowsExactly<InvalidDataException>(() => LoadText(reader, document));

        StringAssert.StartsWith(error.Message, message);
        Assert.AreEqual(1, reader.Fetch<Customer>().Single().Id);
    }

    [TestMethod]
    public void Fetch_InvalidPropertyValueReportsItsOrigin()
    {
        var reader = new MarkDownDataReader();
        LoadText(reader, "# Customer\n| Id |\n|---|\n|@null|");

        var error = Assert.ThrowsExactly<InvalidDataException>(() => reader.Fetch<Customer>());

        StringAssert.StartsWith(error.Message, "Line 4: Cannot assign 'Customer.Id'.");
    }

    private static Stream OpenFixture(string name) =>
        typeof(MarkDownDataReaderTests).Assembly.GetManifestResourceStream(
            $"DotNetCommonTests.Text.DataReading.Fixtures.{name}.md")
        ?? throw new InvalidOperationException($"Missing fixture '{name}'.");

    private static void LoadText(MarkDownDataReader reader, string markdown)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(markdown));
        reader.Load(stream);
    }

    public class AccountRow
    {
        public int AccountId { get; set; }
        public string? Username { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public int RecordType { get; set; } = -1;
        public int SecurityClassId { get; set; } = -1;
        public DateTime? LastLogin { get; set; } = UtcNow;
        public DateTime Created { get; set; }
    }

    public class OrganizationRow
    {
        public int OrganizationId { get; set; }
        public string? Name { get; set; }
        public int RecordType { get; set; } = -1;
        public bool Active { get; set; }
    }

    public class MacroRecord
    {
        public Guid Id { get; set; }
        public DateTime LocalNow { get; set; }
        public DateTime UtcNow { get; set; }
        public DateOnly Today { get; set; }
        public string EmptyText { get; set; } = "initial value";
    }
}
