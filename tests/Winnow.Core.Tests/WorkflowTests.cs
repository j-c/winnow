using System.Globalization;
using System.Text.RegularExpressions;
using Winnow.TestSupport;
using YamlDotNet.Serialization;

namespace Winnow.Core.Tests;

/// <summary>
/// The rules the GitHub workflows must keep (spec 002, research R2, R7 and R9): what starts them, who may write, and what
/// publishing waits for. A mistake here could publish an unchecked image or hand rights to a stranger's pull request.
/// </summary>
public sealed partial class WorkflowTests
{
    private static readonly string Folder = Path.Combine(RepoPaths.Root, ".github", "workflows");

    public static TheoryData<string> Files => [.. Directory.GetFiles(Folder, "*.y*ml").Select(f => Path.GetFileName(f))];

    private static string Text(string file) => File.ReadAllText(Path.Combine(Folder, file));

    private static Dictionary<object, object> Load(string file) =>
        new DeserializerBuilder().Build().Deserialize<Dictionary<object, object>>(Text(file));

    private static Dictionary<object, object> Map(object? node) => Assert.IsType<Dictionary<object, object>>(node);

    private static Dictionary<object, object> Jobs(string file) => Map(Load(file)["jobs"]);

    /// <summary>The job with this display name; names are part of the contract, ids are not.</summary>
    private static (string Id, Dictionary<object, object> Job) JobNamed(string file, string name)
    {
        var (id, job) = Assert.Single(Jobs(file), j => Equals(Map(j.Value).GetValueOrDefault("name"), name));
        return ((string)id, Map(job));
    }

    private static string[] List(object? node) => node switch
    {
        null => [],
        string one => [one],
        List<object> many => [.. many.Select(m => (string)m)],
        Dictionary<object, object> map => [.. map.Keys.Select(k => (string)k)],
        _ => throw new InvalidOperationException("Unexpected node " + node.GetType()),
    };

    private static List<Dictionary<object, object>> Steps(Dictionary<object, object> job) =>
        job.GetValueOrDefault("steps") is List<object> steps ? [.. steps.Select(Map)] : [];

    /// <summary>The write permissions of a job, or of the workflow when the job sets none.</summary>
    private static string[] WritePermissions(Dictionary<object, object> job) =>
        job.GetValueOrDefault("permissions") is Dictionary<object, object> own
            ? [.. own.Where(p => Equals(p.Value, "write")).Select(p => (string)p.Key)]
            : [];

    [GeneratedRegex("^actions/[a-z-]+@[0-9a-f]{40}$")]
    private static partial Regex PinnedOfficialAction();

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_workflow_reads_only_unless_a_job_says_otherwise(string file)
    {
        var permissions = Map(Load(file)["permissions"]);
        Assert.Equal("read", Assert.Single(permissions, p => Equals(p.Key, "contents")).Value);
        Assert.Single(permissions);
        Assert.DoesNotContain("pull_request_target", List(Load(file)["on"]));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_action_is_an_official_one_pinned_to_a_commit(string file)
    {
        foreach (var job in Jobs(file).Values.Select(Map))
        {
            if (job.TryGetValue("uses", out var called))
            {
                Assert.StartsWith("./.github/workflows/", (string)called, StringComparison.Ordinal);
            }

            foreach (var step in Steps(job).Where(s => s.ContainsKey("uses")))
            {
                Assert.Matches(PinnedOfficialAction(), (string)step["uses"]);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_job_has_a_time_limit_and_a_named_runner(string file)
    {
        foreach (var job in Jobs(file).Values.Select(Map).Where(j => !j.ContainsKey("uses")))
        {
            Assert.Equal("ubuntu-24.04", job["runs-on"]);
            Assert.InRange(int.Parse((string)job["timeout-minutes"], CultureInfo.InvariantCulture), 1, 120);
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Text_from_outside_never_becomes_part_of_a_command(string file)
    {
        var commands = Jobs(file).Values.Select(Map).SelectMany(Steps).Where(s => s.ContainsKey("run")).Select(s => (string)s["run"]);

        Assert.All(commands, run => Assert.DoesNotContain("${{", run, StringComparison.Ordinal));
    }

    [Fact]
    public void Checks_start_on_pull_requests_and_when_called_and_never_write()
    {
        Assert.Equal(["pull_request", "workflow_call"], List(Load("checks.yml")["on"]).Order(StringComparer.Ordinal));
        Assert.All(Jobs("checks.yml").Values.Select(Map), job => Assert.DoesNotContain("permissions", job.Keys));
        Assert.DoesNotContain("secrets.", Text("checks.yml"), StringComparison.Ordinal);
    }

    [Fact]
    public void All_checks_passed_waits_for_every_other_check_and_cannot_be_skipped()
    {
        string[] names = ["Formatting", "Build and tests", "Secret scan", "Container image"];
        var (_, gate) = JobNamed("checks.yml", "All checks passed");

        Assert.Equal(names.Select(n => JobNamed("checks.yml", n).Id).Order(StringComparer.Ordinal), List(gate["needs"]).Order(StringComparer.Ordinal));
        Assert.Equal(names.Length + 1, Jobs("checks.yml").Count);
        Assert.Equal("always()", gate["if"]);
        Assert.All(names, n => Assert.DoesNotContain("if", JobNamed("checks.yml", n).Job.Keys));
        Assert.DoesNotContain("continue-on-error", Text("checks.yml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Only_an_older_run_of_a_pull_request_is_cancelled()
    {
        var concurrency = Map(Load("checks.yml")["concurrency"]);

        Assert.Equal("${{ github.event_name == 'pull_request' }}", concurrency["cancel-in-progress"]);
        // A called workflow shares the caller's context, so the run id keeps runs on main and tags apart.
        Assert.Equal("checks-${{ github.event.pull_request.number || github.run_id }}", concurrency["group"]);
    }

    [Fact]
    public void Checks_run_the_same_scripts_as_a_developer_and_keep_the_results_after_a_failure()
    {
        string Commands(string name) => string.Join('\n', Steps(JobNamed("checks.yml", name).Job).Select(s => s.GetValueOrDefault("run")));

        Assert.Contains("scripts/lint.sh", Commands("Formatting"), StringComparison.Ordinal);
        Assert.Contains("scripts/run-tests.sh", Commands("Build and tests"), StringComparison.Ordinal);
        Assert.Contains("scripts/secret-scan.sh", Commands("Secret scan"), StringComparison.Ordinal);
        Assert.Contains("scripts/container-smoke-test.sh", Commands("Container image"), StringComparison.Ordinal);

        var tests = JobNamed("checks.yml", "Build and tests").Job;
        Assert.Contains("postgres", Map(tests["services"]).Keys);
        var upload = Assert.Single(Steps(tests), s => ((string?)s.GetValueOrDefault("uses"))?.StartsWith("actions/upload-artifact@", StringComparison.Ordinal) == true);
        Assert.Equal("always()", upload["if"]);
    }

    [Fact]
    public void The_secret_scan_sees_the_whole_history()
    {
        var checkout = Steps(JobNamed("checks.yml", "Secret scan").Job)[0];

        Assert.Equal("0", Map(checkout["with"])["fetch-depth"]);
    }

    [Fact]
    public void The_image_is_kept_only_when_the_caller_publishes_and_only_after_the_smoke_test()
    {
        var steps = Steps(JobNamed("checks.yml", "Container image").Job);
        var smoke = steps.FindIndex(s => ((string?)s.GetValueOrDefault("run"))?.Contains("container-smoke-test.sh", StringComparison.Ordinal) == true);

        Assert.All(steps[(smoke + 1)..], s => Assert.Equal("inputs.keep-image", s["if"]));
        Assert.NotEmpty(steps[(smoke + 1)..]);
        Assert.Equal("false", Map(Map(Map(Map(Load("checks.yml")["on"])["workflow_call"])["inputs"])["keep-image"])["default"]);
    }
}
