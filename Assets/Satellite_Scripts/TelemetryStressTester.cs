using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Collections.Generic;

public class TelemetryStressTester : MonoBehaviour
{
    [Header("File Settings")]
    public string sourceFile = "sample_vr_frames.ndjson";
    public string outputFile = "random_stress_frames.ndjson";

    [Header("Random Corruption Settings")]
    [Range(0f, 100f)]
    public float corruptionPercentage = 10f;

    public int randomSeed = 42;

    [Header("Corruption Types")]
    public bool invalidJSON = true;
    public bool missingFields = true;
    public bool invalidQuaternion = true;
    public bool impossibleAltitude = true;
    public bool inconsistentAltitude = true;
    public bool duplicateSequence = true;
    public bool outdatedTimestamp = true;
    public bool invalidDeployment = true;
    public bool invalidSunDirection = true;

    [Header("Consecutive Corruption Burst")]
    public bool enableCorruptionBurst = false;
    public int burstStartSequence = 200;
    public int burstLength = 30;

    [Header("Generated Test Statistics")]
    public int totalFrames;
    public int corruptedFrames;
    public int expectedAcceptedFrames;
    public int expectedRejectedFrames;
    public int expectedDroppedFrames;
    public int longestCorruptionBurst;
    public float actualCorruptionPercentage;

    public string generationStatus = "NOT GENERATED";

    private enum CorruptionType
    {
        InvalidJSON,
        MissingFields,
        InvalidQuaternion,
        ImpossibleAltitude,
        InconsistentAltitude,
        DuplicateSequence,
        OutdatedTimestamp,
        InvalidDeployment,
        InvalidSunDirection
    }

    [ContextMenu("Generate Corrupted Test File")]
    public void GenerateTestFile()
    {
        try
        {
            generationStatus = "GENERATING";

            string folder = Application.streamingAssetsPath;

            if (Path.GetFileName(sourceFile) != sourceFile ||
                Path.GetFileName(outputFile) != outputFile ||
                string.IsNullOrWhiteSpace(sourceFile) ||
                string.IsNullOrWhiteSpace(outputFile))
            {
                throw new Exception("Use file names only.");
            }

            string sourcePath = Path.GetFullPath(
                Path.Combine(folder, sourceFile)
            );

            string outputPath = Path.GetFullPath(
                Path.Combine(folder, outputFile)
            );

            // Protect the original mission file.
            if (string.Equals(
                sourcePath,
                outputPath,
                StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    outputFile,
                    "sample_vr_frames.ndjson",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception(
                    "Output cannot overwrite the original file."
                );
            }

            if (!File.Exists(sourcePath))
                throw new Exception("Source file not found.");

            string[] lines = File.ReadAllLines(sourcePath);

            List<int> stateIndices = new List<int>();

            Dictionary<int, JObject> frames =
                new Dictionary<int, JObject>();

            int previousSequence = -1;
            double previousMET = -1;

            // Read the original telemetry.
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                    continue;

                JObject frame;

                using (StringReader sr =
                    new StringReader(lines[i]))
                using (JsonTextReader reader =
                    new JsonTextReader(sr))
                {
                    reader.DateParseHandling =
                        DateParseHandling.None;

                    frame = JObject.Load(reader);
                }

                if ((string)frame["type"] != "state")
                    continue;

                int seq = (int)frame["seq"];
                double met = (double)frame["met_s"];

                if (previousSequence >= 0 &&
                    seq != previousSequence + 1)
                {
                    throw new Exception(
                        "Source sequence is not consecutive."
                    );
                }

                if (met <= previousMET)
                    throw new Exception(
                        "Source mission time is not increasing."
                    );

                previousSequence = seq;
                previousMET = met;

                stateIndices.Add(i);
                frames.Add(i, frame);
            }

            totalFrames = stateIndices.Count;

            if (totalFrames < 3)
                throw new Exception("Not enough state frames.");

            List<CorruptionType> types =
                GetEnabledCorruptionTypes();

            System.Random random =
                new System.Random(randomSeed);

            HashSet<int> selected = new HashSet<int>();

            // Preserve the first and last state frames.
            List<int> candidates = new List<int>();

            for (int i = 1; i < totalFrames - 1; i++)
                candidates.Add(stateIndices[i]);

            // Shuffle candidates using Fisher-Yates.
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);

                int temp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = temp;
            }

            int targetCount = Mathf.Clamp(
                Mathf.RoundToInt(
                    totalFrames * corruptionPercentage / 100f
                ),
                0,
                candidates.Count
            );

            if (targetCount > 0 && types.Count == 0)
            {
                throw new Exception(
                    "Enable at least one corruption type."
                );
            }

            for (int i = 0; i < targetCount; i++)
                selected.Add(candidates[i]);

            HashSet<int> burstIndices = new HashSet<int>();

            // Add optional consecutive corruption.
            if (enableCorruptionBurst)
            {
                long burstEnd =
                    (long)burstStartSequence +
                    Mathf.Max(0, burstLength);

                for (int i = 1; i < totalFrames - 1; i++)
                {
                    int index = stateIndices[i];
                    int seq = (int)frames[index]["seq"];

                    if (seq >= burstStartSequence &&
                        seq < burstEnd)
                    {
                        selected.Add(index);
                        burstIndices.Add(index);
                    }
                }
            }

            List<string> report = new List<string>();

            int lastValidSequence = -1;
            double lastValidMET = -1;

            int currentBurst = 0;
            longestCorruptionBurst = 0;

            // Apply corruption in mission order.
            foreach (int index in stateIndices)
            {
                JObject frame = frames[index];

                int originalSequence = (int)frame["seq"];

                if (!selected.Contains(index))
                {
                    lastValidSequence = originalSequence;
                    lastValidMET = (double)frame["met_s"];

                    currentBurst = 0;
                    continue;
                }

                CorruptionType type;

                if (burstIndices.Contains(index))
                {
                    type = CorruptionType.InvalidQuaternion;
                }
                else
                {
                    type = types[random.Next(types.Count)];
                }

                lines[index] = CorruptFrame(
                    frame,
                    type,
                    lastValidSequence,
                    lastValidMET
                );

                report.Add(
                    "Sequence " + originalSequence +
                    ": " + type
                );

                currentBurst++;

                longestCorruptionBurst = Mathf.Max(
                    longestCorruptionBurst,
                    currentBurst
                );
            }

            // Calculate expected receiver statistics.
            corruptedFrames = selected.Count;

            expectedAcceptedFrames =
                totalFrames - corruptedFrames;

            expectedRejectedFrames = corruptedFrames;
            expectedDroppedFrames = corruptedFrames;

            actualCorruptionPercentage =
                100f * corruptedFrames / totalFrames;

            File.WriteAllLines(outputPath, lines);

            // Save a report alongside the generated file.
            string reportPath =
                outputPath + ".report.txt";

            report.InsertRange(0, new string[]
            {
                "EOSAT-1 TELEMETRY STRESS TEST",
                "Source: " + sourceFile,
                "Output: " + outputFile,
                "Random seed: " + randomSeed,
                "Total frames: " + totalFrames,
                "Corrupted frames: " + corruptedFrames,
                "Expected accepted: " +
                    expectedAcceptedFrames,
                "Expected rejected: " +
                    expectedRejectedFrames,
                "Expected dropped: " +
                    expectedDroppedFrames,
                "Longest corruption burst: " +
                    longestCorruptionBurst,
                "Actual corruption: " +
                    actualCorruptionPercentage.ToString("F2") +
                    "%",
                "",
                "CORRUPTION SCHEDULE",
                ""
            });

            File.WriteAllLines(reportPath, report);

            generationStatus = "SUCCESS";

            Debug.Log(
                "Stress test generated successfully!\n" +
                "File: " + outputFile + "\n" +
                "Accepted: " + expectedAcceptedFrames + "\n" +
                "Rejected: " + expectedRejectedFrames + "\n" +
                "Dropped: " + expectedDroppedFrames + "\n" +
                "Longest burst: " + longestCorruptionBurst
            );

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.Refresh();
#endif
        }
        catch (Exception e)
        {
            generationStatus = "FAILED: " + e.Message;

            Debug.LogError(
                "Stress test generation failed: " +
                e.Message
            );
        }
    }

    List<CorruptionType> GetEnabledCorruptionTypes()
    {
        List<CorruptionType> types =
            new List<CorruptionType>();

        if (invalidJSON)
            types.Add(CorruptionType.InvalidJSON);

        if (missingFields)
            types.Add(CorruptionType.MissingFields);

        if (invalidQuaternion)
            types.Add(CorruptionType.InvalidQuaternion);

        if (impossibleAltitude)
            types.Add(CorruptionType.ImpossibleAltitude);

        if (inconsistentAltitude)
            types.Add(CorruptionType.InconsistentAltitude);

        if (duplicateSequence)
            types.Add(CorruptionType.DuplicateSequence);

        if (outdatedTimestamp)
            types.Add(CorruptionType.OutdatedTimestamp);

        if (invalidDeployment)
            types.Add(CorruptionType.InvalidDeployment);

        if (invalidSunDirection)
            types.Add(CorruptionType.InvalidSunDirection);

        return types;
    }

    string CorruptFrame(
        JObject frame,
        CorruptionType type,
        int lastValidSequence,
        double lastValidMET)
    {
        switch (type)
        {
            case CorruptionType.InvalidJSON:

                return "{\"type\":\"state\", BROKEN_JSON";

            case CorruptionType.MissingFields:

                ((JObject)frame["orbit"])
                    .Remove("vel_eci_km_s");

                break;

            case CorruptionType.InvalidQuaternion:

                frame["attitude"]["q_body_to_eci"] =
                    new JArray(0, 0, 0, 0);

                break;

            case CorruptionType.ImpossibleAltitude:

                frame["orbit"]["alt_km"] = -500;

                break;

            case CorruptionType.InconsistentAltitude:

                frame["orbit"]["alt_km"] = 50000;

                break;

            case CorruptionType.DuplicateSequence:

                frame["seq"] = lastValidSequence;

                break;

            case CorruptionType.OutdatedTimestamp:

                frame["met_s"] = lastValidMET;

                break;

            case CorruptionType.InvalidDeployment:

                frame["deploy"]["wing_py"]["fraction"] =
                    1.5;

                break;

            case CorruptionType.InvalidSunDirection:

                frame["sun"]["dir_eci"] =
                    new JArray(0, 0, 0);

                break;
        }

        return frame.ToString(Formatting.None);
    }
}