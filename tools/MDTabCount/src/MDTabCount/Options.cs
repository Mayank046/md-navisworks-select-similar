// MDTabCount command-line options. Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;

namespace MDTabCount
{
    public sealed class Options
    {
        public const int MinYear = 2017;
        public const int MaxYear = 2022;
        public const int WarnAt = 9;

        public string PluginName = "This plugin";
        public string AppData;
        public string ProgramData;
        public readonly List<string> ProgramFiles = new List<string>();
        public readonly List<string> InstallDirs = new List<string>();
        public string LogPath;
        public string WarnFile;
        public bool NoRegistry;
        public bool JsonOnly;

        public static Options Parse(string[] args)
        {
            var o = new Options();
            if (args == null) return o;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string Next()
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("Missing value for " + a);
                    return args[++i];
                }
                switch (a)
                {
                    case "--plugin-name": o.PluginName = Next(); break;
                    case "--appdata": o.AppData = Next(); break;
                    case "--programdata": o.ProgramData = Next(); break;
                    case "--program-files": o.ProgramFiles.Add(Next()); break;
                    case "--install-dir": o.InstallDirs.Add(Next()); break;
                    case "--log": o.LogPath = Next(); break;
                    case "--warn-file": o.WarnFile = Next(); break;
                    case "--no-registry": o.NoRegistry = true; break;
                    case "--json-only": o.JsonOnly = true; break;
                    case "--help":
                    case "-h":
                        throw new ArgumentException("help");
                    default:
                        throw new ArgumentException("Unknown argument: " + a);
                }
            }
            return o;
        }

        public static string Usage()
        {
            return
                "MDTabCount 1.0.0 - count Navisworks 2017-2022 add-ins per tab (MD plugin rules)." + Environment.NewLine +
                "Usage: MDTabCount [--plugin-name NAME] [--appdata PATH] [--programdata PATH]" + Environment.NewLine +
                "                  [--program-files PATH] [--install-dir PATH] [--no-registry]" + Environment.NewLine +
                "                  [--log PATH] [--warn-file PATH] [--json-only]" + Environment.NewLine +
                "Exit 0 if every Tool add-ins / Import / Export tab has fewer than 9 add-ins." + Environment.NewLine +
                "Exit 2 if any of those tabs has 9 or more. Exit 1 on usage or unexpected error.";
        }
    }
}
