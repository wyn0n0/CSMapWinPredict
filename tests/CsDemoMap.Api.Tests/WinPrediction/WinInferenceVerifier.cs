using System.Text.Json.Nodes;
using CsDemoMap.Api.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CsDemoMap.Api.Tests;

internal static class WinInferenceVerifier
{
    public static async Task VerifyAsync(CancellationToken cancellationToken = default)
    {
        var options = new WinInferenceOptions();
        await using var client = new WinInferenceClient(Options.Create(options), NullLogger<WinInferenceClient>.Instance);
        await client.StartAsync(cancellationToken);
        try
        {
            var mirage = client.ForMap("de_mirage")!;
            var dust2 = client.ForMap("de_dust2")!;
            await CheckFixtures(mirage, WinMapContract.Mirage, options.ModelDirectory, cancellationToken);
            await CheckFixtures(dust2, WinMapContract.Dust2, options.Dust2ModelDirectory, cancellationToken);
            Check(client.GetStatus() == mirage.GetStatus(), "default status should remain Mirage");
            Check(mirage.GetStatus().ArtifactSha256 != dust2.GetStatus().ArtifactSha256, "distinct weights");

            var timelinePredictor = new WinTimelinePredictionService(
                client, NullLogger<WinTimelinePredictionService>.Instance);
            var demo = V4DataVerifier.CreateTimeline(9000);
            DemoTimeline OnMap(string name) => demo with { Metadata = demo.Metadata with { MapName = name } };
            foreach (var map in new[] { "de_inferno", "de_nuke", "unknown" })
            {
                var skipped = await timelinePredictor.PredictAsync(OnMap(map), cancellationToken);
                Check(skipped.Manifest.Status == "unavailable" && skipped.Points.Count == 0 &&
                      skipped.Manifest.ArtifactSha256 is null, "unsupported map must never use a fallback");
            }
            var dustDemo = OnMap("de_dust2");
            var builder = new WinFeatureSampleBuilder();
            var mixed = new[] { builder.Build(demo).Samples.First(), builder.Build(dustDemo).Samples.First() };
            foreach (var worker in new[] { mirage, dust2 })
            {
                try
                {
                    await worker.PredictAsync(mixed, cancellationToken);
                    throw new InvalidOperationException("Mixed-map batch was accepted");
                }
                catch (ArgumentException)
                {
                    Check(worker.GetStatus().Ready, "bad sample must not stop a healthy worker");
                }
            }
            var before = await timelinePredictor.PredictAsync(demo, cancellationToken);
            var dust = await timelinePredictor.PredictAsync(dustDemo, cancellationToken);
            Check(dust.Manifest.Status == "ready" && dust.Points.Count == 2 &&
                  dust.Manifest.SemanticVersion == "dust2-semantics-v4.2" &&
                  dust.Manifest.ArtifactSha256 == dust2.GetStatus().ArtifactSha256, "Dust II routing");
            var timelineResult = await timelinePredictor.PredictAsync(demo, cancellationToken);
            Check(timelineResult.Manifest.ArtifactSha256 == mirage.GetStatus().ArtifactSha256 &&
                  before.Points.Select(p => p.TWin).SequenceEqual(timelineResult.Points.Select(p => p.TWin)),
                  "Mirage predictions after a map change");
            Check(timelineResult.Manifest.Status == "ready", "timeline prediction should be ready");
            Check(timelineResult.Manifest.SampleCount == 2, "timeline manifest sample count");
            Check(timelineResult.Points.Count == 2, "timeline prediction point count");
            Check(
                timelineResult.Points.All(point =>
                    point.RoundId == "s0-a2" && point.RoundNumber == 1 && point.SegmentId == 0),
                "timeline prediction identity");
            Check(
                timelineResult.Points.All(point =>
                    double.IsFinite(point.TWin) && double.IsFinite(point.CTWin) &&
                    Math.Abs(point.TWin + point.CTWin - 1) < 1e-12),
                "timeline prediction probabilities");
        }
        finally
        {
            await client.StopAsync(CancellationToken.None);
        }

        var badConfig = new WinInferenceOptions { Dust2ModelDirectory = options.ModelDirectory };
        await using var isolated = new WinInferenceClient(Options.Create(badConfig), NullLogger<WinInferenceClient>.Instance);
        await isolated.StartAsync(cancellationToken);
        var predictor = new WinTimelinePredictionService(isolated, NullLogger<WinTimelinePredictionService>.Instance);
        var timeline = V4DataVerifier.CreateTimeline(9000);
        var unavailable = await predictor.PredictAsync(
            timeline with { Metadata = timeline.Metadata with { MapName = "de_dust2" } }, cancellationToken);
        Check(unavailable.Manifest is { Status: "unavailable", ArtifactSha256: null,
            SemanticVersion: "dust2-semantics-v4.2" } && unavailable.Points.Count == 0, "wrong model must fail closed");
        Check((await predictor.PredictAsync(timeline, cancellationToken)).Points.Count == 2, "Mirage stays available");
        Console.WriteLine("Win inference checks passed for Mirage and Dust II.");
    }

    private static async Task CheckFixtures(WinInferenceWorker worker, WinMapContract contract,
        string directory, CancellationToken cancellationToken)
    {
        var status = worker.GetStatus();
        Check(status.Ready, $"model should be ready: {status.Error}");
        Check(status.SchemaVersion == WinInferenceClient.SchemaVersion, "schema version should match");
        Check(
            status.SemanticVersion == contract.SemanticVersion,
            "semantic version should match");
        Check(status.FeatureCount == 98, "feature count should match the v4 manifest");
        Check(status.SelfTestFixtures == 3, "Python startup fixtures should pass");
        var fixturePath = ResolveFixturePath(directory);
        var fixtures = JsonNode.Parse(await File.ReadAllTextAsync(fixturePath, cancellationToken))!
            .AsArray();
        var samples = fixtures.Select((fixture, index) => BuildSample(fixture!.AsObject(), index))
            .ToArray();
        var predictions = await worker.PredictAsync(
            samples.Select(value => value.Sample).ToArray(),
            cancellationToken);
        Check(predictions.Count == samples.Length, "prediction count should match");
        for (var index = 0; index < predictions.Count; index++)
        {
            Check(
                Math.Abs(predictions[index].TWin - samples[index].ExpectedTWin) < 1e-12,
                $"fixture {index} should match across .NET and Python");
            Check(
                Math.Abs(predictions[index].TWin + predictions[index].CTWin - 1) < 1e-12,
                $"fixture {index} probabilities should sum to one");
        }
    }

    private static (WinInferenceSample Sample, double ExpectedTWin) BuildSample(
        JsonObject fixture,
        int index)
    {
        var flattened = fixture["features"]?.AsObject() ??
            throw new InvalidOperationException($"Fixture {index} has no features.");
        var roundNumber = (int)(flattened["roundNumber"]?.GetValue<double>() ??
            throw new InvalidOperationException($"Fixture {index} has no roundNumber."));
        var mapName = flattened["mapName"]?.GetValue<string>() ??
            throw new InvalidOperationException($"Fixture {index} has no mapName.");
        var features = new JsonObject();
        foreach (var property in flattened)
        {
            if (!property.Key.StartsWith("features.", StringComparison.Ordinal))
                continue;
            SetPath(features, property.Key["features.".Length..], property.Value?.DeepClone());
        }
        var phase = features["phase"]?.GetValue<string>() ??
            throw new InvalidOperationException($"Fixture {index} has no phase.");
        var expected = fixture["expectedTWin"]?.GetValue<double>() ??
            throw new InvalidOperationException($"Fixture {index} has no expectedTWin.");
        return (
            new WinInferenceSample(
                Tick: index,
                DemoTimeSeconds: index,
                RoundId: $"fixture-{index}",
                SegmentId: 0,
                roundNumber,
                mapName,
                phase,
                features),
            expected);
    }

    private static void SetPath(JsonObject root, string path, JsonNode? value)
    {
        var parts = path.Split('.');
        var current = root;
        foreach (var part in parts[..^1])
        {
            if (current[part] is not JsonObject nested)
            {
                nested = new JsonObject();
                current[part] = nested;
            }
            current = nested;
        }
        current[parts[^1]] = value;
    }

    private static string ResolveFixturePath(string directory)
    {
        var configured = Path.Combine(directory, "inference-fixtures.json");
        foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var current = new DirectoryInfo(root); current is not null; current = current.Parent)
            {
                var candidate = Path.Combine(current.FullName, configured);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        throw new FileNotFoundException("Cannot locate v4 inference fixtures.", configured);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
