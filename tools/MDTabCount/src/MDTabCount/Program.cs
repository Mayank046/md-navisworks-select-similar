// MDTabCount entry point. Author: MD (Mayank Dholariya)
using System;
using System.IO;
using System.Text;

namespace MDTabCount
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                if (args != null)
                {
                    foreach (var a in args)
                        if (a == "--help" || a == "-h")
                        {
                            Console.WriteLine(Options.Usage());
                            return 0;
                        }
                }

                Options opt;
                try { opt = Options.Parse(args); }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.Message);
                    Console.Error.WriteLine(Options.Usage());
                    return 1;
                }

                var installs = NavisworksLocator.Find(opt);
                var report = TabCounter.Run(installs, opt);

                if (!opt.JsonOnly)
                    ReportWriter.WriteHuman(report, Console.Out);
                Console.WriteLine(ReportWriter.ToJson(report));

                if (!string.IsNullOrEmpty(opt.LogPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(opt.LogPath)) ?? ".");
                    File.WriteAllText(opt.LogPath, ReportWriter.ToLog(report), new UTF8Encoding(false));
                }
                if (!string.IsNullOrEmpty(opt.WarnFile) && report.HasWarning)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(opt.WarnFile)) ?? ".");
                    File.WriteAllText(opt.WarnFile, ReportWriter.AllWarnings(report) + Environment.NewLine, new UTF8Encoding(false));
                }

                return report.HasWarning ? 2 : 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("MDTabCount error: " + ex);
                return 1;
            }
        }
    }
}
