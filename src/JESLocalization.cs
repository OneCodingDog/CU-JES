using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace JustEnoughSurvivors
{
    public static class JESLocalization
    {
        private class LocaleFile
        {
            public Dictionary<string, string> ui = new Dictionary<string, string>();
            public Dictionary<string, List<string>> dialogue = new Dictionary<string, List<string>>();
            public List<Dictionary<string, List<string>>> character = new List<Dictionary<string, List<string>>>();
        }

        private static readonly Dictionary<string, string> DefaultUI = new Dictionary<string, string>
        {
            ["injured_title"] = "Injured survivor",
            ["injured_desc"] = "They're still breathing... For now.",
            ["depressed_title"] = "Depressed survivor",
            ["depressed_desc"] = "They're still breathing... For now.",
            ["ui_talk"] = "Talk",
            ["ui_talk_desc"] = "Say a few reassuring words to calm them down. Depends on your INT and current mood.",
            ["ui_med_progress"] = "Need: +{0} HP to stabilize",
            ["ui_npc_mood"] = "State: {0}",
            ["ui_carry"] = "Carry",
            ["ui_carry_desc"] = "Carry the survivor."
        };

        private static readonly Dictionary<string, List<string>>[] DefaultCharacterDialogue =
        {
            new Dictionary<string, List<string>>
            {
                ["Injured_Call_Help"] = new List<string>
                {
                    "H-hey... please! Over here... I'm bleeding out!",
                    "Don't just walk past me... please, I really need help!",
                    "H-hey... you're alive! Please, help me...",
                    "P-please... don't leave me down here... I can't stand up..."
                },
                ["Injured_Request_Meds"] = new List<string>
                {
                    "Bandages, dressings, rags... anything to wrap these wounds, please, before I bleed out.",
                    "Do you have any bandages or dressings? Just enough to stop the bleeding...",
                    "Just wrap it up... I can't stop the bleeding myself..."
                },
                ["Injured_Request_Meds_Hurt"] = new List<string>
                {
                    "Ugh... why did you do that?!",
                    "No more... please..."
                },
                ["D3_Successful_Rescue"] = new List<string>
                {
                    "I... I no longer bleeding now. Thank you, buddy.",
                    "You saved my life! I won't forget this.",
                    "Thought I was done for down here. You're a lifesaver, buddy."
                },
                ["Depressed_Talk_Response"] = new List<string>
                {
                    "...Why are you even bothering with me?",
                    "I don't know how much longer I can keep doing this...",
                    "Just leave me alone. You're wasting your breath...",
                    "I'm so tired... of everything..."
                },
                ["A1_Soothing_Success"] = new List<string>
                {
                    "I feel a little better now... Thank you. For staying.",
                    "Maybe... maybe things aren't completely over yet. Thanks for everything, buddy.",
                    "I didn't think anyone down here still cared... Thank you."
                },
                ["E2_Return_See_Dead"] = new List<string>
                {
                    "They didn't make it.",
                    "Shit... they couldn't hold on while I was gone...",
                    "I shouldn't have left them alone..."
                },
                ["D3_Too_Late"] = new List<string>
                {
                    "Dammit... I was right there. If only I'd been a little faster.",
                    "I almost had them patched up... it wasn't enough.",
                    "No, no, no! Come on, stay with me! ...Shit."
                },
                ["Betrayal_Kill"] = new List<string>
                {
                    "... I saved them just to kill them myself...",
                    "Why did I even pull them back from the edge... just to do this? F-fuck..."
                },
                ["Depressed_Indirect_Death"] = new List<string>
                {
                    "I pushed them over the edge... they were already breaking, and I hit them...",
                    "God... I drove them to it. That blood is on my paws..."
                },
                ["survivorgiveitemrefuse"] = new List<string>
                {
                    "No. That won't help me.",
                    "Keep it... that won't save me.",
                    "That's not going to stop this..."
                }
            },
            new Dictionary<string, List<string>>
            {
                ["Injured_Call_Help"] = new List<string>
                {
                    "You there, assist me at once. I am losing an unacceptable amount of blood.",
                    "Ahem... excuse me! I require immediate medical assistance."
                },
                ["Injured_Request_Meds"] = new List<string>
                {
                    "Dressings, gauze, sutures... kindly hand over anything to wrap this before my demise.",
                    "I require proper bandages or dressings. Do not make me repeat myself... please.",
                    "If you possess saline or blood bag, that would at least slow my demise."
                },
                ["Injured_Request_Meds_Hurt"] = new List<string>
                {
                    "Tch... utterly barbaric!",
                    "You imbecile—you have torn me open worse!"
                },
                ["Injured_Plea_Critical"] = new List<string>
                {
                    "This is... severely suboptimal... My vision is failing...",
                    "So cold... I refuse to perish in a place like this... please...",
                    "I cannot... maintain consciousness much longer... hurry, I implore you...",
                    "How dreadfully cruel... You truly mean to watch me perish here..."
                },
                ["D3_Successful_Rescue"] = new List<string>
                {
                    "Hmph... adequate field care. You have my sincere gratitude.",
                    "My vitals are stabilizing. I am indebted to you.",
                    "Acceptable work... Though I admit, I would not have survived without you.",
                    "Thank you. Truly. I did not expect kindness down in this place."
                },
                ["Depressed_Talk_Response"] = new List<string>
                {
                    "...Spare me the platitudes. There is no rational point in continuing.",
                    "It is... becoming increasingly difficult to see any reason to endure this.",
                    "Look around us. Statistically, survival is a delusion.",
                    "Every floor only gets worse... Why prolong the inevitable?"
                },
                ["A1_Soothing_Success"] = new List<string>
                {
                    "Ahem... I believe I have regained my composure. Thank you for your patience.",
                    "Perhaps I was being overly fatalistic. I appreciate your persistence—truly.",
                    "If you insist on surviving this nightmare, I shall endeavor to do the same."
                },
                ["E2_Return_See_Dead"] = new List<string>
                {
                    "I arrived too late. Their injuries proved fatal in my absence.",
                    "Unfortunate... They could not endure until my return."
                },
                ["D3_Too_Late"] = new List<string>
                {
                    "Tch... my intervention was insufficient. What a waste.",
                    "I was right beside them, yet I still failed to stabilize them in time.",
                    "I am too slow. A pathetic display of rescue."
                },
                ["Betrayal_Kill"] = new List<string>
                {
                    "I restored their life only to extinguish it myself. I am truly an irredeemable monster.",
                    "What an abhorrent, senseless act... After saving them, I am ashamed."
                },
                ["Depressed_Indirect_Death"] = new List<string>
                {
                    "My violence pushed an already unstable mind past the breaking point. I am responsible.",
                    "I struck someone on the brink... Their death is indirectly my doing."
                },
                ["survivorgiveitemrefuse"] = new List<string>
                {
                    "I refuse.",
                    "Do I look like I have any use for that right now?",
                    "Are you mocking me? Bring something actually helpful. Ple-please..."
                }
            },
            new Dictionary<string, List<string>>
            {
                ["Injured_Call_Help"] = new List<string>
                {
                    "Fri-end! Du-ne... hurt bad... yel-low leak!",
                    "Nggghrr... Du-ne... nee-d help! Do not walk aw-ay!",
                    "Rrrghh... Du-ne hurt bad... fri-end stay!"
                },
                ["D3_Successful_Rescue"] = new List<string>
                {
                    "Yel-low leak stop! Fri-end sa-ve Du-ne!",
                    "Du-ne live! Good fri-end! Du-ne gi-ve gif-t!",
                    "Good fix, fri-end! Du-ne re-mem-ber!"
                },
                ["E2_Return_See_Dead"] = new List<string>
                {
                    "Fri-end stop mov-e... Du-ne too slow. Mmm... fr-ee foo-d?",
                    "Du-ne come back... fri-end dead now. Wast-e not...",
                    "Fri-end cold now... Du-ne too slow.",
                    "... Du-ne take thin-g now."
                },
                ["D3_Too_Late"] = new List<string>
                {
                    "Du-ne gi-ve fix thin-g... still die. Too weak...",
                    "Grrhh... Du-ne try help, not fast e-nough.",
                    "Grrhh! Why fri-end so weak?!"
                },
                ["Betrayal_Kill"] = new List<string>
                {
                    "Du-ne fix fri-end... then Du-ne win! DU-NE STRROOOONG!",
                    "Help fri-end, then beat fri-end! Now Du-ne take all thin-g!"
                },
                ["Depressed_Indirect_Death"] = new List<string>
                {
                    "Du-ne hit... fri-end break self. Too weak...",
                    "Du-ne barely hit! Fri-end end self... weird..."
                },
                ["Injured_Plea_Critical"] = new List<string>
                {
                    "Du-ne nee-d FIX! Fri-end he-lp!",
                    "Yel-low leak... Du-ne so co-ld...",
                    "Du-ne feel dar-k... Fri-end he-lp...",
                    "Du-ne... not read-y..."
                },
                ["Injured_Request_Meds"] = new List<string>
                {
                    "Fri-end fix du-ne... he-lp!",
                    "Du-ne ne-ed fix thin-g. Fri-end has?",
                    "Gi-ve fix thin-g! Du-ne get weak!"
                },
                ["demo_Injured_bleeding"] = new List<string>
                {
                    "Du-ne leak... fri-end he-lp!",
                    "Du-ne bleed... fri-end he-lp!",
                    "Grrhhhh! Du-ne hurt!"
                },
                ["survivorgiveitemrefuse"] = new List<string>
                {
                    "Fri-end Du-mb?",
                    "Not fix thin-g! Du-ne not wan-t!",
                    "Grrhh... thin-g use-less! Take ba-ck"
                }
            }
        };

        private static LocaleFile _loaded = new LocaleFile();
        private static string _loadedForLang;

        public static void Load()
        {
            string activeLang = Locale.currentLangName;
            if (string.IsNullOrEmpty(activeLang))
            {
                activeLang = "en";
            }

            _loadedForLang = activeLang;
            _loaded = new LocaleFile();

            try
            {
                string pluginDir = Path.GetDirectoryName(typeof(JESPlugin).Assembly.Location)
                    ?? Path.Combine(Paths.PluginPath, "JES");
                string langDir = Path.Combine(pluginDir, "lang");
                if (!Directory.Exists(langDir))
                {
                    JESPlugin.Log?.LogWarning($"JES lang directory not found at '{langDir}', using embedded English defaults.");
                    return;
                }

                string targetPath = FindLangFile(langDir, activeLang) ?? FindLangFile(langDir, "en");
                if (targetPath == null)
                {
                    JESPlugin.Log?.LogWarning($"No locale JSON found in '{langDir}', using embedded English defaults.");
                    return;
                }

                var parsed = JsonConvert.DeserializeObject<LocaleFile>(File.ReadAllText(targetPath));
                if (parsed != null)
                {
                    if (parsed.ui != null) _loaded.ui = parsed.ui;
                    if (parsed.dialogue != null) _loaded.dialogue = parsed.dialogue;
                    if (parsed.character != null) _loaded.character = parsed.character;
                }
            }
            catch (Exception ex)
            {
                JESPlugin.Log?.LogWarning($"Failed loading JES locale '{activeLang}': {ex.Message}");
            }
        }

        private static void EnsureFreshLanguage()
        {
            string current = Locale.currentLangName;
            if (!string.IsNullOrEmpty(current) &&
                !string.Equals(current, _loadedForLang, StringComparison.OrdinalIgnoreCase))
            {
                Load();
            }
        }

        private static string FindLangFile(string langDir, string code)
        {
            string candidate = Path.Combine(langDir, code + ".json");
            if (File.Exists(candidate)) return candidate;

            foreach (string file in Directory.GetFiles(langDir, "*.json"))
            {
                if (string.Equals(Path.GetFileNameWithoutExtension(file), code, StringComparison.OrdinalIgnoreCase))
                {
                    return file;
                }
            }
            return null;
        }

        public static string GetUI(string key)
        {
            EnsureFreshLanguage();
            if (_loaded.ui != null && _loaded.ui.TryGetValue(key, out string val) && !string.IsNullOrEmpty(val))
            {
                return val;
            }
            return DefaultUI.TryGetValue(key, out string fallback) ? fallback : key;
        }

        public static string GetUIFormatted(string key, params object[] args)
        {
            string template = GetUI(key);
            try
            {
                return string.Format(template, args);
            }
            catch
            {
                return template;
            }
        }

        public static string GetDialogue(string key, int charIndex = 0)
        {
            return ApplyDebugPrefix(ResolveRawDialogue(key, charIndex));
        }

        private static string ApplyDebugPrefix(string line)
        {
            return JESConfig.DebugDialoguePrefix != null && JESConfig.DebugDialoguePrefix.Value && !string.IsNullOrEmpty(line)
                ? "[JES] " + line
                : line;
        }

        private static string ResolveRawDialogue(string key, int charIndex)
        {
            EnsureFreshLanguage();

            if (TryPickLine(_loaded.character, charIndex, key, out string loadedCharLine))
            {
                //JESPlugin.Log.LogInfo($"Got {loadedCharLine} for char {charIndex}");
                return loadedCharLine;
            }

            JESPlugin.Log.LogWarning($"Failed to fetch line with key={key} for char {charIndex}, fallback to hardcoded lines");

            if (TryPickLine(DefaultCharacterDialogue, charIndex, key, out string defaultCharLine))
            {
                return defaultCharLine;
            }

            JESPlugin.Log.LogWarning($"Failed to fetch line with key={key} with hardcoded one, for char {charIndex}, fallback to legacy schema");

            if (_loaded.dialogue != null &&
                _loaded.dialogue.TryGetValue(key, out List<string> legacyLines) &&
                legacyLines != null &&
                legacyLines.Count > 0)
            {
                return legacyLines[UnityEngine.Random.Range(0, legacyLines.Count)];
            }

            JESPlugin.Log.LogWarning($"WTH... Failed to fetech line with key={key} with legacy mode, for char {charIndex}, fallback to last rescort");

            if (charIndex != 0)
            {
                if (TryPickLine(_loaded.character, 0, key, out string fallbackLoadedLine))
                {
                    JESPlugin.Log.LogWarning($"Fallback to char 0's {key} line");
                    JESPlugin.Log.LogWarning($"Fallback line: {fallbackLoadedLine}");
                    return fallbackLoadedLine;
                }

                if (TryPickLine(DefaultCharacterDialogue, 0, key, out string fallbackDefaultLine))
                {
                    JESPlugin.Log.LogWarning($"Fallback to char 0's {key} line");
                    JESPlugin.Log.LogWarning($"Fallback line: {fallbackDefaultLine}");
                    return fallbackDefaultLine;
                }
            }

            return key;
        }

        public static string GetCharacterName(int charIndex)
        {
            return charIndex switch
            {
                0 => "Experiment",
                1 => "Milky",
                2 => "Dune",
                _ => $"Char{charIndex}"
            };
        }

        private static bool TryPickLine(IList<Dictionary<string, List<string>>> pools, int charIndex, string key, out string line)
        {
            line = null;
            if (pools == null || charIndex < 0 || charIndex >= pools.Count || pools[charIndex] == null)
            {
                return false;
            }

            if (pools[charIndex].TryGetValue(key, out List<string> lines) && lines != null && lines.Count > 0)
            {
                line = lines[UnityEngine.Random.Range(0, lines.Count)];
                return true;
            }

            return false;
        }
        // demo game walkaround for dune injured
        public static List<string> GetVanillaCharacterLines(string key, int chr, bool isCritical = false)
        {
            if (Locale.currentLang == null)
            {
                Locale.LoadLanguage();
            }

            var chars = Locale.currentLang?.character;
            if (chars != null && chars.Length > 0)
            {
                if (chr >= 0 && chr < chars.Length && chars[chr] != null &&
                    chars[chr].TryGetValue(key, out List<string> lines) && lines != null && lines.Count > 0)
                {
                    return lines;
                }
                JESPlugin.Log.LogWarning($"Failed to get the vanilla line with key={key}, for char {chr}");
                // Dialogue expansion for dune. For now, full release game can't access the it, only demo user can
                // But the exposed method should make future upgrade easier
                // For injured dune in demo version of the game
                if (chr == 2)
                {
                    lines = GetDuneCustomizedLines(key, chr, isCritical);
                    if (lines != null)
                    {
                        return lines;
                    }
                }
                
                if (chars[0] != null && chars[0].TryGetValue(key, out List<string> fallbackLines) &&
                    fallbackLines != null && fallbackLines.Count > 0)
                {
                    return fallbackLines;
                }
            }

            return new List<string> { key };
        }

        public static List<String> GetDuneCustomizedLines(string key, int chr, bool isCritical = false)
        {
            if (key == null || chr != 2)
            {
                JESPlugin.Log.LogWarning($"Wrong function call for char {chr} key={key}. Use GetVanillaCharacterLines instead");
                return GetVanillaCharacterLines(key, chr, isCritical);
            }
            
            if (key == "lastmoments" && !isCritical)
                {
                    // For first encounter
                    return new List<string> { GetDialogue("Injured_Call_Help", chr) };
                }
                if (key == "lastmoments" && isCritical){
                    // For med reqs
                    return new List<string> { GetDialogue("Injured_Plea_Critical", chr)};
                }
                if (key == "cantBreathe")
                {
                    return new List<string> { GetDialogue("Injured_Request_Meds", chr) };
                }
                if (key == "bleedingheavy")
                {
                    return new List<string> { GetDialogue("Injured_Plea_Critical", chr) };
                }
                if (key == "bleeding")
                {
                    return new List<string> { GetDialogue("demo_Injured_bleeding", chr) };
                }
                // Cant reach in demo?
                // if (key == "bigpain")
                // {
                    
                // }

                
            return new List<string> { key };
        }

        public static string PickVanillaCharacterLine(string key, int chr, bool isCritical = false)
        {
            List<string> lines = GetVanillaCharacterLines(key, chr, isCritical);
            return lines[UnityEngine.Random.Range(0, lines.Count)];
        }
    }
}
