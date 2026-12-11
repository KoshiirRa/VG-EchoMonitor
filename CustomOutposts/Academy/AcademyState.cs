using System;
using System.Collections.Generic;
using Behaviour.Crew;
using LightJson;
using Source.Personnel;

namespace CustomOutposts.Academy;

public enum RetrainingJobKind
{
    SkillReroll = 0,
    CaptainTreeRetrain = 1,
}

public sealed class RetrainingJobState
{
    public string OfficerGuid { get; set; } = string.Empty;
    public RetrainingJobKind Kind { get; set; } = RetrainingJobKind.SkillReroll;
    public ShipCaptainTreeType TargetCaptainTree { get; set; } = ShipCaptainTreeType.Combat;
    public ShipCaptainVariant TargetCaptainVariant { get; set; } = ShipCaptainVariant.Regular;
    public float ElapsedSeconds { get; set; }
    public float DurationSeconds { get; set; } = 300f;

    public float Progress01 => DurationSeconds <= 0f ? 1f : Math.Min(1f, Math.Max(0f, ElapsedSeconds / DurationSeconds));
    public float RemainingSeconds => Math.Max(0f, DurationSeconds - ElapsedSeconds);

    public JsonObject ToJson()
    {
        return new JsonObject
        {
            ["officerGuid"] = OfficerGuid ?? string.Empty,
            ["kind"] = Kind.ToString(),
            ["targetTree"] = TargetCaptainTree.ToString(),
            ["targetVariant"] = TargetCaptainVariant.ToString(),
            ["elapsed"] = ElapsedSeconds,
            ["duration"] = DurationSeconds,
        };
    }

    public static RetrainingJobState FromJson(JsonValue json)
    {
        if (!json.IsJsonObject) return null;
        var obj = json.AsJsonObject;
        string guid = obj["officerGuid"].IsString ? obj["officerGuid"].AsString : null;
        if (string.IsNullOrEmpty(guid)) return null;

        var job = new RetrainingJobState
        {
            OfficerGuid = guid,
            ElapsedSeconds = AcademyState.SafeNonNegativeFloat(obj["elapsed"], 0f),
            DurationSeconds = AcademyState.SafeNonNegativeFloat(obj["duration"], 300f),
        };

        if (obj["kind"].IsString && Enum.TryParse<RetrainingJobKind>(obj["kind"].AsString, ignoreCase: true, out var kind))
            job.Kind = kind;
        if (obj["targetTree"].IsString && Enum.TryParse<ShipCaptainTreeType>(obj["targetTree"].AsString, ignoreCase: true, out var tree))
            job.TargetCaptainTree = tree;
        if (obj["targetVariant"].IsString && Enum.TryParse<ShipCaptainVariant>(obj["targetVariant"].AsString, ignoreCase: true, out var variant))
            job.TargetCaptainVariant = variant;

        if (job.DurationSeconds <= 0f) job.DurationSeconds = 300f;
        if (job.ElapsedSeconds < 0f) job.ElapsedSeconds = 0f;
        return job;
    }
}

/// <summary>
/// Per-station runtime and persisted state for an Officer Academy outpost.
/// </summary>
public sealed class AcademyState
{
    public const string SaveJsonKey = "academyData";

    public List<string> TrainingOfficerGuids { get; } = new();
    public float TuitionCreditAccumulator { get; set; }
    public bool TrainingPausedLowCredits { get; set; }

    public Profession HeadhuntFocus { get; set; } = Profession.None;
    public float NextHeadhuntRefreshSeconds { get; set; }
    public float ScoutNowCooldownSeconds { get; set; }
    public List<OfficerData> Candidates { get; } = new();

    public RetrainingJobState ActiveRetrainingJob { get; set; }

    public JsonObject ToJson()
    {
        var trainingArr = new JsonArray();
        for (int i = 0; i < TrainingOfficerGuids.Count; i++)
        {
            if (!string.IsNullOrEmpty(TrainingOfficerGuids[i]))
                trainingArr.Add(TrainingOfficerGuids[i]);
        }

        var candArr = new JsonArray();
        for (int i = 0; i < Candidates.Count; i++)
        {
            if (Candidates[i] != null)
                candArr.Add(Candidates[i].ToJson());
        }

        var obj = new JsonObject
        {
            ["trainingGuids"] = trainingArr,
            ["headhuntFocus"] = HeadhuntFocus.ToString(),
            ["nextHeadhuntRefresh"] = NextHeadhuntRefreshSeconds,
            ["scoutNowCooldown"] = ScoutNowCooldownSeconds,
            ["candidates"] = candArr,
        };

        if (ActiveRetrainingJob != null)
        {
            obj["retrainingJob"] = ActiveRetrainingJob.ToJson();
        }

        return obj;
    }

    public static AcademyState FromJson(JsonValue json)
    {
        var state = new AcademyState();
        if (!json.IsJsonObject) return state;

        var obj = json.AsJsonObject;

        if (obj["trainingGuids"].IsJsonArray)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in obj["trainingGuids"].AsJsonArray)
            {
                if (item.IsString && !string.IsNullOrEmpty(item.AsString) && seen.Add(item.AsString))
                {
                    state.TrainingOfficerGuids.Add(item.AsString);
                }
            }
        }

        if (obj["headhuntFocus"].IsString &&
            Enum.TryParse<Profession>(obj["headhuntFocus"].AsString, ignoreCase: true, out var focus))
        {
            state.HeadhuntFocus = focus;
        }

        state.NextHeadhuntRefreshSeconds = SafeNonNegativeFloat(obj["nextHeadhuntRefresh"], 0f);
        state.ScoutNowCooldownSeconds = SafeNonNegativeFloat(obj["scoutNowCooldown"], 0f);

        if (obj["candidates"].IsJsonArray)
        {
            foreach (var item in obj["candidates"].AsJsonArray)
            {
                if (!item.IsJsonObject) continue;
                try
                {
                    var officer = OfficerData.FromJson(item);
                    if (officer != null) state.Candidates.Add(officer);
                }
                catch
                {
                    // Skip malformed candidate entries gracefully.
                }
            }
        }

        if (obj.ContainsKey("retrainingJob"))
        {
            state.ActiveRetrainingJob = RetrainingJobState.FromJson(obj["retrainingJob"]);
        }

        return state;
    }

    public static float SafeNonNegativeFloat(JsonValue value, float fallback)
    {
        if (!value.IsNumber) return fallback;
        double d = value.AsNumber;
        if (double.IsNaN(d) || double.IsInfinity(d) || d > float.MaxValue) return fallback;
        return d < 0.0 ? 0f : (float)d;
    }
}
