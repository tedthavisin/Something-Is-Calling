using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using static SomethingIsCalling.EditorTools.SetupUtil;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Reads the tables of <c>Assets/RadioCalls/RadioScript_v2.md</c> into one <see cref="RadioLine"/> asset per line
    /// (<c>Assets/Game/Night/Lines/&lt;ID&gt;.asset</c>, with its clip from <c>Assets/RadioCalls/AudioV2/&lt;ID&gt;.wav</c>) and
    /// the <see cref="NightScript"/> that puts them in order (<c>Assets/Game/Night/Night.asset</c>). Edit the script and
    /// run it again: assets are updated in place, so references to them survive.
    /// </summary>
    public static class RadioScriptImporter
    {
        public const string ScriptPath = "Assets/RadioCalls/RadioScript_v2.md";
        public const string AudioDir = "Assets/RadioCalls/AudioV2";
        public const string NightDir = "Assets/Game/Night";
        public const string LineDir = NightDir + "/Lines";
        public const string NightPath = NightDir + "/Night.asset";

        [MenuItem("Tools/Something Is Calling/Import Radio Script")]
        public static void RunFromMenu() => Run();

        public static NightScript Run()
        {
            var tables = ReadTables(File.ReadAllLines(ScriptPath));
            Folder(NightDir);
            Folder(LineDir);
            var night = AssetDatabase.LoadAssetAtPath<NightScript>(NightPath);
            if (night == null)
            {
                night = ScriptableObject.CreateInstance<NightScript>();
                AssetDatabase.CreateAsset(night, NightPath);
            }
            night.beats.Clear();
            night.pool.Clear();
            night.fakeReplies.Clear();
            night.missed.Clear();
            night.hallucinations.Clear();
            night.acknowledgements.Clear();
            night.sightings.Clear();
            night.reportRight = night.reportNothing = night.reportWrong = night.reportChase = null;
            night.blackoutThought = night.patrolThought = null;
            night.ownVoiceThought = night.climbingThought = night.binocularsThought = null;
            night.stoveTaunt = null;
            night.ignoredChain.Clear();
            _lastReport = "";
            var lines = new Dictionary<string, RadioLine>();
            var problems = new List<string>();

            foreach (var table in tables)
            {
                switch (table.Section)
                {
                    case "The night":
                        foreach (var row in table.Rows) ReadNightRow(night, lines, row, problems);
                        break;
                    case "The Echo's pool":
                        foreach (var row in table.Rows)
                        {
                            var line = Line(lines, row["ID"], ParseVoice(row["Voice"]), LineKind.Fake, row["Line"]);
                            line.piecedFrom = Pieces(row["Pieced from"]);
                            line.wants = ParseLure(row["Wants"]);
                            line.look = ParseLook(line.id, row.TryGetValue("Look", out var look) ? look : "", problems);
                            line.tier = row["Insanity"] == "High" ? 2 : row["Insanity"] == "Mid" ? 1 : 0;
                            int from = ParseTime(row["From"]);
                            var unlock = night.beats.FirstOrDefault(b =>
                                b.line.kind == LineKind.Fake && b.minute == from && b.line.voice == line.voice);
                            line.unlockedBy = unlock != null ? unlock.line.id : "";
                            if (unlock == null) problems.Add($"{line.id}: no story fake in {line.voice}'s voice at {row["From"]}");
                            night.pool.Add(line);
                        }
                        break;
                    case "Replies to a fake":
                        foreach (var row in table.Rows)
                        {
                            var line = Line(lines, row["ID"], Voice.You, LineKind.Reply, row["Line"]);
                            line.offeredFor = row["Offered for"] == "Any fake" ? Voice.None : ParseVoice(row["Offered for"]);
                            night.fakeReplies.Add(line);
                        }
                        break;
                    case "Missed-call lines":
                        foreach (var row in table.Rows)
                        {
                            var line = Line(lines, row["ID"], Voice.Dispatch, LineKind.Missed, row["Line"]);
                            // M03 chases a report; the others are for calls nobody answered
                            if (row.TryGetValue("Notes", out var n) && n.Contains("report")) night.reportChase = line;
                            else night.missed.Add(line);
                        }
                        break;
                    case "Reports":
                        foreach (var row in table.Rows)
                        {
                            string id = row["ID"];
                            row.TryGetValue("Notes", out var notes);
                            notes = notes ?? "";
                            if (id.StartsWith("A")) night.acknowledgements.Add(Line(lines, id, Voice.You, LineKind.Reply, row["Line"]));
                            else if (id.StartsWith("S")) night.sightings.Add(Line(lines, id, Voice.You, LineKind.Reply, row["Line"]));
                            else
                            {
                                var line = Line(lines, id, Voice.Dispatch, LineKind.Real, row["Line"]);
                                if (notes.StartsWith("Wrong")) night.reportWrong = line;
                                else if (notes.Contains("nothing")) night.reportNothing = line;
                                else night.reportRight = line;
                            }
                        }
                        break;
                    case "The player, to himself":
                        foreach (var row in table.Rows)
                        {
                            var line = Line(lines, row["ID"], Voice.You, LineKind.Reply, row["Line"]);
                            if (row["ID"] == "T01") night.blackoutThought = line;
                            else if (row["ID"] == "T02") night.patrolThought = line;
                            else if (row["ID"] == "T05") night.ownVoiceThought = line;
                            else if (row["ID"] == "T06") night.climbingThought = line;
                            else if (row["ID"] == "T07") night.binocularsThought = line;
                        }
                        break;
                    case "The Echo's taunts":
                        foreach (var row in table.Rows)
                        {
                            var line = Line(lines, row["ID"], ParseVoice(row["Voice"]), LineKind.Fake, row["Line"]);
                            line.piecedFrom = new string[0];
                            line.wants = ParseLure(row["Wants"]);
                            line.look = EchoLook.None;
                            line.tier = 0;
                            line.unlockedBy = "";
                            if (line.id.StartsWith("XS")) night.stoveTaunt = line;
                            else night.ignoredChain.Add(line);
                        }
                        break;
                    case "Radio hallucinations":
                        foreach (var row in table.Rows)
                            night.hallucinations.Add(Line(lines, row["ID"], Voice.None, LineKind.Hallucination, row["What plays"]));
                        break;
                }
            }

            foreach (var line in lines.Values)
            {
                line.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{line.id}.wav");
                // N03 is the player's own last reply, made at runtime
                if (line.clip == null && line.id != "N03") problems.Add($"{line.id}: no clip at {AudioDir}/{line.id}.wav");
                foreach (var piece in line.piecedFrom)
                    if (!lines.ContainsKey(piece)) problems.Add($"{line.id}: pieced from {piece}, which isn't in the script");
                EditorUtility.SetDirty(line);
            }
            // a report call is answered "copy, looking now"; what was seen is offered once it has played
            foreach (var beat in night.beats.Where(b => b.report))
            {
                beat.replies.AddRange(night.acknowledgements);
                if (!lines.ContainsKey(beat.answer)) problems.Add($"{beat.line.id}: the answer {beat.answer} isn't in the script");
            }
            if (night.reportRight == null || night.reportWrong == null || night.reportChase == null)
                problems.Add("Ruth's report answers (R01 to R03) or M03 are missing");
            // line assets left over from lines no longer in the script
            foreach (var guid in AssetDatabase.FindAssets("t:RadioLine", new[] { LineDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!lines.ContainsKey(Path.GetFileNameWithoutExtension(path))) AssetDatabase.DeleteAsset(path);
            }
            foreach (var beat in night.beats)
                if (!beat.Timed && !beat.after.EndsWith(NightScript.AfterReport) && !lines.ContainsKey(beat.after))
                    problems.Add($"{beat.line.id}: plays after {beat.after}, which isn't in the script");
            EditorUtility.SetDirty(night);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Night] Imported {lines.Count} lines: {night.beats.Count} beats, {night.pool.Count} pool fakes, " +
                      $"{night.fakeReplies.Count} replies to fakes, {night.missed.Count} missed-call lines, " +
                      $"{night.hallucinations.Count} hallucinations.");
            foreach (var p in problems) Debug.LogWarning("[Night] " + p);
            return night;
        }

        static void ReadNightRow(NightScript night, Dictionary<string, RadioLine> lines, Dictionary<string, string> row,
                                 List<string> problems)
        {
            string type = row["Type"];
            bool report = type == "Report";
            var kind = report ? LineKind.Real : (LineKind)Enum.Parse(typeof(LineKind), type);
            var line = Line(lines, row["ID"], ParseVoice(row["Voice"]), kind, row["Line"]);
            string notes = row["Notes"];
            string time = row["Time"];
            string after = time.StartsWith("after ") ? time.Substring(6).Trim() : "";
            // "after the report": once the player has reported to the last report call
            if (after == "the report")
            {
                if (_lastReport.Length == 0) problems.Add($"{line.id}: after the report, but no report call comes before it");
                after = _lastReport + NightScript.AfterReport;
            }

            if (kind == LineKind.Reply)
            {
                var to = night.BeatFor(after);
                if (to == null) problems.Add($"{line.id}: a reply after {after}, which hasn't played yet in the script");
                else to.replies.Add(line);
                return;
            }

            var m = Regex.Match(notes, @"Pieced from ([A-Z0-9 /]+)");
            line.piecedFrom = m.Success ? Pieces(m.Groups[1].Value) : new string[0];
            m = Regex.Match(notes, @"Wants: (\w+)");
            line.wants = m.Success ? ParseLure(m.Groups[1].Value) : Lure.None;
            if (kind == LineKind.Fake)
            {
                m = Regex.Match(notes, @"Look: (\w+)\.");
                line.look = ParseLook(line.id, m.Success ? m.Groups[1].Value : "", problems);
            }

            var beat = new NightScript.Beat
            {
                line = line,
                after = after,
                minute = after.Length > 0 ? 0 : ParseTime(time),
                task = ParseTask(notes),
                silent = kind == LineKind.Source || notes.Contains("Part of "),
                insteadOfAnswer = notes.Contains("instead of R01"),
            };
            if (report)
            {
                beat.report = true;
                _lastReport = line.id;
                m = Regex.Match(notes, @"Look: (\w+)\.");
                if (m.Success) beat.look = (Side)Enum.Parse(typeof(Side), m.Groups[1].Value);
                else problems.Add($"{line.id}: a report with no \"Look: <side>.\"");
                m = Regex.Match(notes, @"Answer: ([A-Z]\d+) \((\w+)\)");
                if (m.Success)
                {
                    beat.answer = m.Groups[1].Value;
                    beat.nothingThere = m.Groups[2].Value == "nothing";
                }
                else problems.Add($"{line.id}: a report with no \"Answer: S0n (thing).\"");
            }
            night.beats.Add(beat);
        }

        static string _lastReport = "";

        static EchoLook ParseLook(string id, string value, List<string> problems)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0) return EchoLook.None;
            if (Enum.TryParse(value, out EchoLook look)) return look;
            problems.Add($"{id}: Look \"{value}\" isn't North, East, South, West or Stairs");
            return EchoLook.None;
        }

        static RadioLine Line(Dictionary<string, RadioLine> lines, string id, Voice voice, LineKind kind, string text)
        {
            string path = $"{LineDir}/{id}.asset";
            var line = AssetDatabase.LoadAssetAtPath<RadioLine>(path);
            if (line == null)
            {
                line = ScriptableObject.CreateInstance<RadioLine>();
                AssetDatabase.CreateAsset(line, path);
            }
            line.id = id;
            line.name = id;
            line.voice = voice;
            line.kind = kind;
            line.text = text;
            line.caption = Caption(text, kind == LineKind.Fake);
            line.piecedFrom = new string[0];
            line.wants = Lure.None;
            line.tier = 0;
            line.unlockedBy = "";
            line.offeredFor = Voice.None;
            lines[id] = line;
            return line;
        }

        /// <summary>The text without its [audio tags]; a fake's pieces are joined by pauses.</summary>
        public static string Caption(string text, bool fake)
        {
            string s = Regex.Replace(text, @"\[[^\]]*\]", "");
            if (fake) s = s.Replace(" / ", "... ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            s = Regex.Replace(s, @"^(\.\.\.\s*)+", "");
            return s;
        }

        /// <summary>"23:57" is three minutes before midnight (-3), "02:40" is 160.</summary>
        static int ParseTime(string time)
        {
            var parts = time.Trim().Split(':');
            int minutes = int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
            return minutes >= 12 * 60 ? minutes - 24 * 60 : minutes;
        }

        static Voice ParseVoice(string s) => (Voice)Enum.Parse(typeof(Voice), s.Trim());

        static Lure ParseLure(string s) => s.Trim() == "Out" ? Lure.Out : s.Trim() == "Open" ? Lure.Open : Lure.None;

        static string[] Pieces(string s) => s.Split('/').Select(p => p.Trim()).Where(p => p.Length > 0 && p != "—" && p != "-").ToArray();

        static NightTask ParseTask(string notes)
        {
            var m = Regex.Match(notes, @"Task: ([^.]+)\.");
            if (!m.Success) return NightTask.None;
            string t = m.Groups[1].Value;
            if (t.Contains("stove")) return NightTask.Stove;
            if (t.Contains("generator")) return NightTask.Generator;
            if (t.Contains("stairs")) return NightTask.Stairs;
            if (t.Contains("sweep")) return NightTask.Sweep;
            if (t.Contains("flashlight")) return NightTask.Flashlight;
            Debug.LogWarning($"[Night] Unknown task \"{t}\".");
            return NightTask.None;
        }

        // ------------------------------------------------------------------ markdown tables
        class Table
        {
            public string Section;
            public readonly List<Dictionary<string, string>> Rows = new List<Dictionary<string, string>>();
        }

        /// <summary>Every table whose first column is ID, with the "## " section it sits in.</summary>
        static List<Table> ReadTables(string[] text)
        {
            var tables = new List<Table>();
            string section = "";
            string[] header = null;
            Table current = null;
            for (int i = 0; i < text.Length; i++)
            {
                string raw = text[i].Trim();
                if (raw.StartsWith("## ")) section = raw.Substring(3).Trim();
                if (!raw.StartsWith("|"))
                {
                    header = null;
                    current = null;
                    continue;
                }
                var cells = raw.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                if (header == null)
                {
                    header = cells;
                    if (cells[0] == "ID")
                    {
                        current = new Table { Section = section };
                        tables.Add(current);
                    }
                    continue;
                }
                if (current == null || cells.All(c => c.Trim('-', ':').Length == 0)) continue;   // the --- row
                var row = new Dictionary<string, string>();
                for (int c = 0; c < header.Length; c++) row[header[c]] = c < cells.Length ? cells[c] : "";
                current.Rows.Add(row);
            }
            return tables;
        }
    }
}
