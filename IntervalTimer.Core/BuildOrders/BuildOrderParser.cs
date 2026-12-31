using System;
using System.Collections.Generic;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>
    /// Parses RTS Overlay AoE4 build-order JSON. Lenient where the overlay is lenient
    /// (civilization string or list, optional author/source/time/builder, extra fields ignored)
    /// and reports validation errors instead of throwing.
    /// </summary>
    public static class BuildOrderParser
    {
        public static BuildOrderParseResult Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return BuildOrderParseResult.Fail("Build order JSON is empty.");

            object rootValue;
            try
            {
                rootValue = BuildOrderJson.Parse(json);
            }
            catch (FormatException ex)
            {
                return BuildOrderParseResult.Fail("Invalid JSON: " + ex.Message);
            }
            catch (Exception ex)
            {
                return BuildOrderParseResult.Fail("Could not parse JSON: " + ex.Message);
            }

            var root = BuildOrderJson.AsObject(rootValue);
            if (root == null)
                return BuildOrderParseResult.Fail("Build order JSON root must be an object.");

            var result = new BuildOrderParseResult();
            var build = new BuildOrder();

            object nameValue;
            if (!root.TryGetValue("name", out nameValue) || string.IsNullOrWhiteSpace(BuildOrderJson.AsString(nameValue)))
            {
                result.Errors.Add("Missing or empty \"name\".");
                build.Name = "Untitled build";
            }
            else
            {
                build.Name = BuildOrderJson.AsString(nameValue).Trim();
            }

            object civValue;
            if (!root.TryGetValue("civilization", out civValue) || civValue == null)
            {
                result.Errors.Add("Missing \"civilization\".");
            }
            else
            {
                ReadCivilizations(civValue, build.Civilizations, result);
            }

            object authorValue;
            if (root.TryGetValue("author", out authorValue) && authorValue != null)
                build.Author = BuildOrderJson.AsString(authorValue) ?? string.Empty;

            object sourceValue;
            if (root.TryGetValue("source", out sourceValue) && sourceValue != null)
                build.Source = BuildOrderJson.AsString(sourceValue) ?? string.Empty;

            object stepsValue;
            if (!root.TryGetValue("build_order", out stepsValue))
            {
                result.Errors.Add("Missing \"build_order\".");
            }
            else
            {
                var steps = BuildOrderJson.AsArray(stepsValue);
                if (steps == null)
                {
                    result.Errors.Add("\"build_order\" must be an array.");
                }
                else if (steps.Count == 0)
                {
                    result.Errors.Add("\"build_order\" is empty.");
                }
                else
                {
                    for (var i = 0; i < steps.Count; i++)
                    {
                        var step = ReadStep(steps[i], i, result);
                        if (step != null) build.Steps.Add(step);
                    }
                    if (build.Steps.Count == 0)
                        result.Errors.Add("No usable steps in \"build_order\".");
                }
            }

            result.BuildOrder = build;
            result.Success = result.Errors.Count == 0 && build.Steps.Count > 0;
            return result;
        }

        private static void ReadCivilizations(object civValue, IList<string> target, BuildOrderParseResult result)
        {
            var list = BuildOrderJson.AsArray(civValue);
            if (list != null)
            {
                if (list.Count == 0)
                {
                    result.Errors.Add("\"civilization\" list is empty.");
                    return;
                }
                for (var i = 0; i < list.Count; i++)
                {
                    var name = BuildOrderJson.AsString(list[i]);
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        result.Warnings.Add("Ignored an empty civilization entry.");
                        continue;
                    }
                    target.Add(name.Trim());
                }
                if (target.Count == 0)
                    result.Errors.Add("\"civilization\" list has no usable names.");
                return;
            }

            var single = BuildOrderJson.AsString(civValue);
            if (string.IsNullOrWhiteSpace(single))
                result.Errors.Add("\"civilization\" must be a string or a list of strings.");
            else
                target.Add(single.Trim());
        }

        private static BuildOrderStep ReadStep(object value, int index, BuildOrderParseResult result)
        {
            var prefix = "Step " + (index + 1) + ": ";
            var obj = BuildOrderJson.AsObject(value);
            if (obj == null)
            {
                result.Errors.Add(prefix + "step must be an object.");
                return null;
            }

            var step = new BuildOrderStep();
            step.PopulationCount = ReadIntField(obj, "population_count", -1, prefix, result, true);
            step.VillagerCount = ReadIntField(obj, "villager_count", -1, prefix, result, true);
            step.Age = ReadIntField(obj, "age", -1, prefix, result, true);
            if (step.Age > 4)
                result.Warnings.Add(prefix + "age " + step.Age + " is outside 1-4; keeping the value.");

            object resourcesValue;
            if (!obj.TryGetValue("resources", out resourcesValue) || resourcesValue == null)
            {
                result.Errors.Add(prefix + "missing \"resources\".");
            }
            else
            {
                var resources = BuildOrderJson.AsObject(resourcesValue);
                if (resources == null)
                {
                    result.Errors.Add(prefix + "\"resources\" must be an object.");
                }
                else
                {
                    step.Resources.Food = ReadIntField(resources, "food", -1, prefix + "resources.", result, true);
                    step.Resources.Wood = ReadIntField(resources, "wood", -1, prefix + "resources.", result, true);
                    step.Resources.Gold = ReadIntField(resources, "gold", -1, prefix + "resources.", result, true);
                    step.Resources.Stone = ReadIntField(resources, "stone", -1, prefix + "resources.", result, true);
                    if (resources.ContainsKey("builder"))
                        step.Resources.Builder = ReadIntField(resources, "builder", -1, prefix + "resources.", result, false);
                    else if (resources.ContainsKey("builders"))
                        step.Resources.Builder = ReadIntField(resources, "builders", -1, prefix + "resources.", result, false);
                }
            }

            object notesValue;
            if (!obj.TryGetValue("notes", out notesValue) || notesValue == null)
            {
                result.Errors.Add(prefix + "missing \"notes\".");
            }
            else
            {
                var notes = BuildOrderJson.AsArray(notesValue);
                if (notes != null)
                {
                    for (var n = 0; n < notes.Count; n++)
                    {
                        var note = BuildOrderJson.AsString(notes[n]);
                        if (note == null)
                        {
                            result.Warnings.Add(prefix + "ignored a non-string note.");
                            continue;
                        }
                        step.Notes.Add(note);
                    }
                }
                else
                {
                    var single = notesValue as string;
                    if (single != null)
                    {
                        // RTS Overlay expects an array; accept a single string so pasted notes still load.
                        step.Notes.Add(single);
                        result.Warnings.Add(prefix + "\"notes\" was a string; wrapped it as a one-item list.");
                    }
                    else
                    {
                        result.Errors.Add(prefix + "\"notes\" must be an array of strings.");
                    }
                }
            }

            object timeValue;
            if (obj.TryGetValue("time", out timeValue) && timeValue != null)
            {
                var timeText = BuildOrderJson.AsString(timeValue);
                if (timeText != null) timeText = timeText.Trim();
                if (!string.IsNullOrEmpty(timeText))
                {
                    step.TimeText = timeText;
                    step.TimeSeconds = BuildOrderTime.ParseToSeconds(timeText);
                    if (step.TimeSeconds < 0)
                        result.Warnings.Add(prefix + "time \"" + timeText + "\" is not a valid m:ss value.");
                }
            }

            return step;
        }

        private static int ReadIntField(
            Dictionary<string, object> obj,
            string key,
            int fallback,
            string prefix,
            BuildOrderParseResult result,
            bool required)
        {
            object value;
            if (!obj.TryGetValue(key, out value) || value == null)
            {
                if (required) result.Errors.Add(prefix + "missing \"" + key + "\".");
                else result.Warnings.Add(prefix + "missing \"" + key + "\"; using " + fallback + ".");
                return fallback;
            }

            int number;
            if (BuildOrderJson.TryGetInt(value, out number)) return number;

            result.Warnings.Add(prefix + "\"" + key + "\" is not an integer; using " + fallback + ".");
            return fallback;
        }
    }
}
