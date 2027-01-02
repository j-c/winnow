using System.Diagnostics;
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

    private const string BrowserJob = "Browser tests (${{ matrix.engine }}${{ matrix.part && format(', part {0} of 2', matrix.part) }})";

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
        string[] names = ["Formatting", "Build and tests", BrowserJob, "Secret scan", "Container image"];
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
        Assert.Contains("scripts/run-tests.sh code", Commands("Build and tests"), StringComparison.Ordinal);
        Assert.Contains("scripts/run-tests.sh browsers", Commands(BrowserJob), StringComparison.Ordinal);
        Assert.Contains("scripts/secret-scan.sh", Commands("Secret scan"), StringComparison.Ordinal);
        Assert.Contains("scripts/container-smoke-test.sh", Commands("Container image"), StringComparison.Ordinal);

        var tests = JobNamed("checks.yml", "Build and tests").Job;
        Assert.Contains("postgres", Map(tests["services"]).Keys);
        Assert.All(new[] { "Build and tests", BrowserJob }, name =>
        {
            var upload = Assert.Single(Steps(JobNamed("checks.yml", name).Job), s => ((string?)s.GetValueOrDefault("uses"))?.StartsWith("actions/upload-artifact@", StringComparison.Ordinal) == true);
            Assert.Equal("always()", upload["if"]);
        });
    }

    [Fact]
    public void The_browser_tests_run_in_every_engine_and_one_that_fails_does_not_stop_the_others()
    {
        var job = JobNamed("checks.yml", BrowserJob).Job;
        var strategy = Map(job["strategy"]);

        Assert.Equal("false", strategy["fail-fast"]);
        var matrix = Map(strategy["matrix"]);
        Assert.Equal(["engine", "include"], List(matrix).Order(StringComparer.Ordinal)); // an "exclude" could leave out a part
        Assert.Equal(["chromium", "webkit"], List(matrix["engine"]));
        // Each part runs what the other leaves out, so without one of them tests in Firefox would be missing and nothing would fail.
        var parts = Assert.IsType<List<object>>(matrix["include"]).Select(Map).ToList();
        Assert.Equal([("firefox", "1"), ("firefox", "2")], parts.Select(p => ((string)p["engine"], (string)p["part"])));
        Assert.Equal("${{ matrix.engine }}", Map(job["env"])["WINNOW_BROWSERS"]);
        Assert.Equal("${{ matrix.part }}", Map(job["env"])["WINNOW_BROWSER_PART"]);
    }

    [Fact]
    public void Every_job_that_builds_the_interface_has_the_same_node_as_the_image()
    {
        var image = Regex.Match(File.ReadAllText(Path.Combine(RepoPaths.Root, "Dockerfile")), @"^FROM node:(\d+)-alpine AS ui$", RegexOptions.Multiline).Groups[1].Value;

        Assert.NotEmpty(image);
        Assert.All(new[] { "Formatting", "Build and tests", BrowserJob }, name =>
        {
            var node = Assert.Single(Steps(JobNamed("checks.yml", name).Job), s => ((string?)s.GetValueOrDefault("uses"))?.StartsWith("actions/setup-node@", StringComparison.Ordinal) == true);
            Assert.Equal(image, Map(node["with"])["node-version"]);
        });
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

    [Fact]
    public void Publishing_starts_only_for_main_and_version_tags()
    {
        var push = Map(Assert.Single(Map(Load("publish.yml")["on"]), e => Equals(e.Key, "push")).Value);

        Assert.Single(Map(Load("publish.yml")["on"]));
        Assert.Equal(["main"], List(push["branches"]));
        Assert.Equal(["v*"], List(push["tags"]));
        Assert.Equal(2, push.Count);
    }

    [Fact]
    public void Nothing_is_published_before_the_push_is_validated_and_every_check_has_passed()
    {
        var validate = JobNamed("publish.yml", "Validate").Id;
        var (checksId, checks) = JobNamed("publish.yml", "Checks");
        var publish = JobNamed("publish.yml", "Publish").Job;

        Assert.Equal("./.github/workflows/checks.yml", checks["uses"]);
        Assert.Equal("true", Map(checks["with"])["keep-image"]);
        Assert.Equal([validate], List(checks["needs"]));
        Assert.Equal("needs.validate.outputs.has-image != 'true'", checks["if"]); // see the next test
        Assert.Equal([validate, checksId], List(publish["needs"]));
        Assert.DoesNotContain("if", publish.Keys); // an "if" could let it run after a failed check
        Assert.DoesNotContain("docker build", Text("publish.yml"), StringComparison.Ordinal);
        Assert.DoesNotContain("build-image", Text("publish.yml"), StringComparison.Ordinal);
    }

    /// <summary>
    /// The checks are left out only for a version of a commit whose image is published, and then Publish is skipped with them. The job that
    /// runs instead gets no image: it can add a name to the published one, and nothing else.
    /// </summary>
    [Fact]
    public void A_version_of_a_published_image_is_added_without_checks_and_cannot_bring_an_image_of_its_own()
    {
        var (validateId, validate) = JobNamed("publish.yml", "Validate");
        var version = JobNamed("publish.yml", "Version").Job;

        Assert.Equal([validateId], List(version["needs"]));
        Assert.Equal("needs.validate.outputs.has-image == 'true'", version["if"]);
        Assert.Equal("${{ steps.validate.outputs.has-image }}", Map(validate["outputs"])["has-image"]);
        Assert.Equal("read", Map(validate["permissions"])["packages"]);

        var command = (string)Steps(version)[^1]["run"];
        Assert.Contains("publish_image.py publish --version", command, StringComparison.Ordinal);
        Assert.DoesNotContain("--image", command, StringComparison.Ordinal);
        Assert.DoesNotContain(Steps(version), s => ((string?)s.GetValueOrDefault("uses"))?.StartsWith("actions/download-artifact@", StringComparison.Ordinal) == true);
    }

    /// <summary>
    /// One of the two jobs before it is always skipped, so without the "if" GitHub would skip this one too. It looks at the commits and
    /// versions itself, for which it needs the whole history.
    /// </summary>
    [Fact]
    public void Latest_and_dev_move_after_every_merge_and_every_version_but_only_if_something_was_published()
    {
        var (publishId, versionId) = (JobNamed("publish.yml", "Publish").Id, JobNamed("publish.yml", "Version").Id);
        var moving = JobNamed("publish.yml", "Moving tags").Job;

        Assert.Equal([publishId, versionId], List(moving["needs"]));
        Assert.Equal($"!cancelled() && (needs.{publishId}.result == 'success' || needs.{versionId}.result == 'success')", moving["if"]);
        Assert.Equal("0", Map(Steps(moving)[0]["with"])["fetch-depth"]);
        Assert.Equal("python3 scripts/ci/publish_image.py move-tags", Steps(moving)[^1]["run"]);
    }

    [Fact]
    public void Only_the_jobs_that_publish_may_write_packages()
    {
        var writers = Files.Select(f => (string)f.Data).SelectMany(f => Jobs(f).Values.Select(Map).Where(j => WritePermissions(j).Length > 0)
            .Select(j => (File: f, Job: (string)j["name"], Rights: string.Join(',', WritePermissions(j)))));

        Assert.Equal([("publish.yml", "Moving tags", "packages"), ("publish.yml", "Publish", "packages"), ("publish.yml", "Version", "packages")], writers.OrderBy(w => w.Job, StringComparer.Ordinal));
    }

    [Fact]
    public void Publishing_waits_its_turn_per_commit_and_moving_the_tags_waits_its_turn_overall()
    {
        var publish = Map(JobNamed("publish.yml", "Publish").Job["concurrency"]);
        var version = Map(JobNamed("publish.yml", "Version").Job["concurrency"]);
        var moving = Map(JobNamed("publish.yml", "Moving tags").Job["concurrency"]);

        Assert.Equal("publish-${{ needs.validate.outputs.commit }}", publish["group"]);
        Assert.Equal(publish, version);
        Assert.Equal("publish-moving-tags", moving["group"]);
        Assert.Equal("false", publish["cancel-in-progress"]);
        Assert.Equal("false", moving["cancel-in-progress"]);
        Assert.DoesNotContain("concurrency", Load("publish.yml").Keys); // a group for the whole run would drop merges
    }

    [Theory]
    [InlineData("branch", "success success success skipped success", true)]
    [InlineData("branch", "success success success skipped cancelled", true)] // replaced by a newer run that does the same work
    [InlineData("branch", "success success success skipped skipped", false)]
    [InlineData("branch", "success success success skipped failure", false)]
    [InlineData("branch", "success failure skipped skipped skipped", false)]
    [InlineData("branch", "success success cancelled skipped skipped", false)]
    [InlineData("branch", "success skipped skipped success success", false)] // a merge is always checked
    [InlineData("tag", "success success success skipped success", true)]
    [InlineData("tag", "success success success skipped cancelled", true)]
    [InlineData("tag", "success skipped skipped success success", true)] // the image was there already
    [InlineData("tag", "success skipped skipped success cancelled", true)]
    [InlineData("tag", "success skipped skipped success failure", false)]
    [InlineData("tag", "success skipped skipped success skipped", false)]
    [InlineData("tag", "success skipped skipped failure skipped", false)]
    [InlineData("tag", "success skipped skipped skipped skipped", false)]
    [InlineData("tag", "success failure skipped skipped skipped", false)]
    [InlineData("tag", "failure skipped skipped skipped skipped", false)]
    [InlineData("tag", "success success failure skipped skipped", false)]
    public void Published_tells_a_published_image_from_a_failed_run(string refType, string results, bool published)
    {
        var job = JobNamed("publish.yml", "Published").Job;
        Assert.Equal("always()", job["if"]);
        Assert.Equal(["validate", "checks", "publish", "version", "moving-tags"], List(job["needs"]));
        var step = Assert.Single(Steps(job));
        var start = new ProcessStartInfo("bash") { ArgumentList = { "-e", "-c", (string)step["run"] }, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var (variable, result) in new[] { "VALIDATE", "CHECKS", "PUBLISH", "VERSION", "MOVING_TAGS" }.Zip(results.Split(' ')))
        {
            Assert.Contains(variable, Map(step["env"]).Keys);
            start.Environment[variable] = result;
        }

        start.Environment["GITHUB_REF_TYPE"] = refType;
        using var bash = Process.Start(start)!;
        bash.StandardOutput.ReadToEnd();
        bash.WaitForExit();

        Assert.Equal(published, bash.ExitCode == 0);
    }

    [Fact]
    public void The_yt_dlp_update_runs_twice_a_day_or_by_hand_and_never_twice_at_once()
    {
        var workflow = Load("yt-dlp-update.yml");

        Assert.Equal(["schedule", "workflow_dispatch"], List(workflow["on"]).Order(StringComparer.Ordinal));
        var cron = (string)Map(Assert.Single((List<object>)Map(workflow["on"])["schedule"]))["cron"];
        Assert.Matches(@"^[1-9]\d? \d{1,2},\d{1,2} \* \* \*$", cron);
        var hours = cron.Split(' ')[1].Split(',').Select(h => int.Parse(h, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(12, hours[1] - hours[0]);
        Assert.Equal("yt-dlp-update", Map(workflow["concurrency"])["group"]);
        Assert.Equal("false", Map(workflow["concurrency"])["cancel-in-progress"]);
    }

    [Fact]
    public void The_updaters_key_is_used_once_in_an_environment_of_its_own_for_a_token_with_two_rights()
    {
        var (_, job) = Assert.Single(Jobs("yt-dlp-update.yml"));
        Assert.Equal("yt-dlp-update", Map(job)["environment"]);

        var token = Map(Assert.Single(Steps(Map(job)), s => ((string?)s.GetValueOrDefault("uses"))?.StartsWith("actions/create-github-app-token@", StringComparison.Ordinal) == true)["with"]);
        Assert.Equal("${{ secrets.UPDATER_APP_PRIVATE_KEY }}", token["private-key"]);
        Assert.Equal(["client-id", "permission-contents", "permission-pull-requests", "private-key"], token.Keys.Select(k => (string)k).Order(StringComparer.Ordinal));
        Assert.Single(Directory.GetFiles(Folder).SelectMany(File.ReadAllLines), line => line.Contains("secrets.", StringComparison.Ordinal));
    }

    [Fact]
    public void The_updater_waits_for_jobs_that_exist()
    {
        var script = File.ReadAllText(Path.Combine(RepoPaths.Root, "scripts", "ci", "ytdlp_update.py"));

        Assert.Contains($"CHECK_BEFORE_MERGE = \"{JobNamed("checks.yml", "All checks passed").Job["name"]}\"", script, StringComparison.Ordinal);
        Assert.Contains($"CHECK_AFTER_MERGE = \"{JobNamed("publish.yml", "Published").Job["name"]}\"", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_a_run_started_by_hand_can_skip_the_wait_for_a_new_release()
    {
        var (name, value) = Assert.Single(Map(Map(Map(Load("yt-dlp-update.yml")["on"])["workflow_dispatch"])["inputs"]));
        var input = Map(value);
        Assert.Equal("skip-wait", name);
        Assert.Equal("boolean", input["type"]);
        Assert.Equal("false", input["default"]);
        var script = File.ReadAllText(Path.Combine(RepoPaths.Root, "scripts", "ci", "ytdlp_update.py"));
        var days = Regex.Match(script, @"^ADOPT_AFTER = timedelta\(days=(\d+)\)$", RegexOptions.Multiline).Groups[1].Value;
        Assert.Contains($"{days} days", (string)input["description"], StringComparison.Ordinal);

        var (_, job) = Assert.Single(Jobs("yt-dlp-update.yml"));
        var step = Assert.Single(Steps(Map(job)), s => s.ContainsKey("env") && Map(s["env"]).ContainsKey("SKIP_WAIT"));
        Assert.Equal("${{ inputs.skip-wait }}", Map(step["env"])["SKIP_WAIT"]);
        Assert.Equal("python3 scripts/ci/ytdlp_update.py", step["run"]);
    }

    [Fact]
    public void Stacks_and_documentation_name_the_published_image()
    {
        foreach (var stack in new[] { "deploy/stack.yml", "deploy/examples/postgres/stack.yml" })
        {
            var yaml = new DeserializerBuilder().Build().Deserialize<Dictionary<object, object>>(File.ReadAllText(Path.Combine(RepoPaths.Root, stack)));
            Assert.Equal("ghcr.io/j-c/winnow:latest", Map(Map(yaml["services"])["winnow"])["image"]);
        }

        var readers = new[] { "deploy", "docs" }.SelectMany(d => Directory.GetFiles(Path.Combine(RepoPaths.Root, d), "*", SearchOption.AllDirectories))
            .Append(Path.Combine(RepoPaths.Root, "README.md"));
        Assert.All(readers, file =>
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("ghcr.io/example", text, StringComparison.Ordinal);
            Assert.DoesNotContain("<image>", text, StringComparison.Ordinal);
        });
    }
}
