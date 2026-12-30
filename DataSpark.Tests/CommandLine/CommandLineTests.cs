using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DataSpark.Tests.CommandLine;

/// <summary>
/// Runs the real program, from a folder other than its own, against a small database.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandLineTests
{
    private readonly string _original = Directory.GetCurrentDirectory();
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("dataspark-cli-");

    [TestInitialize]
    public void CreateDatabase()
    {
        Directory.SetCurrentDirectory(_folder.FullName);
        using var connection = new SqliteConnection("Data Source=shop.db;Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE Users (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);
            CREATE TABLE Orders (Id INTEGER PRIMARY KEY, Total REAL);
            INSERT INTO Users VALUES (1, 'Pat');
            INSERT INTO Orders VALUES (1, 9.5);
            """;
        command.ExecuteNonQuery();
    }

    [TestCleanup]
    public void Cleanup()
    {
        Directory.SetCurrentDirectory(_original);
        Environment.ExitCode = 0;
        SqliteConnection.ClearAllPools();
        _folder.Delete(true);
    }

    [TestMethod]
    [DataRow("--help")]
    [DataRow("discover", "--path", ".")]
    [DataRow("schema", "--path", ".", "--format", "json")]
    [DataRow("schema", "--path", ".", "--format", "markdown")]
    public async Task Main_Succeeds(params string[] args) =>
        Assert.AreEqual(0, await Program.Main(args));

    [TestMethod]
    [DataRow(null, 2)]
    [DataRow("Users", 1)]
    public async Task Export_WritesTheChosenTablesOrAllOfThem(string? tables, int expectedFiles)
    {
        string[] args = ["export", "--path", ".", "--output", "out"];
        Assert.AreEqual(0, await Program.Main(tables is null ? args : [.. args, "--tables", tables]));

        var files = Directory.GetFiles("out", "*.csv", SearchOption.AllDirectories);
        Assert.HasCount(expectedFiles, files);
        StringAssert.Contains(File.ReadAllText(files.Single(f => f.Contains("Users"))), "Pat");
    }

    [TestMethod]
    public async Task Generate_WritesAClassForEachTable()
    {
        Assert.AreEqual(0, await Program.Main(["generate", "--path", ".", "--output", "gen", "--namespace", "MyApp.Models"]));

        var files = Directory.GetFiles("gen", "*.cs", SearchOption.AllDirectories);
        Assert.HasCount(2, files);
        StringAssert.Contains(File.ReadAllText(files[0]), "MyApp.Models");
    }
}
