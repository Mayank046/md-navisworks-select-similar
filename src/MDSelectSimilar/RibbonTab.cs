// MD Select Similar - own ribbon tab "MD Select Similar" (v1.0.2). Author: MD (Mayank Dholariya)
// The button runs the same command as the old Tool add-ins button (MDSelectSimilar.Show), which is now
// AddInLocation.None. Navisworks 2017-2022 crash at start-up when exactly 10 add-ins are on
// Tool add-ins 1, so MD plugins use their own tab.
using System;
using System.IO;
using System.Windows.Forms;
using Autodesk.Navisworks.Api.Plugins;

namespace MDSelectSimilar
{
    [Plugin("MDSelectSimilar.Ribbon", Ids.Developer, DisplayName = Ids.DisplayName)]
    [RibbonLayout("MDSelectSimilar.xaml")]
    [RibbonTab("ID_MDSS_Tab", DisplayName = "MD Select Similar")]
    [Command("ID_MDSS_Show", DisplayName = "Select Similar", Icon = "Images\\MDSelectSimilar_16.png", LargeIcon = "Images\\MDSelectSimilar_32.png", ToolTip = Ids.ToolTip)]
    public sealed class RibbonTabHandler : CommandHandlerPlugin
    {
        public override int ExecuteCommand(string name, params string[] parameters)
        {
            if (name != "ID_MDSS_Show") return 0;
            try
            {
                PluginRecord rec = Autodesk.Navisworks.Api.Application.Plugins.FindPlugin("MDSelectSimilar.Show." + Ids.Developer);
                if (rec == null) { MessageBox.Show("MD Select Similar: command not found. Please reinstall.", "MD Select Similar"); return 0; }
                if (!rec.IsLoaded) rec.LoadPlugin();
                AddInPlugin cmd = rec.LoadedPlugin as AddInPlugin;
                return cmd != null ? cmd.Execute(parameters) : 0;
            }
            catch (Exception ex)
            {
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MDSelectSimilar");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "ribbon.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + Environment.NewLine);
                }
                catch { }
                MessageBox.Show(ex.Message, "MD Select Similar");
                return 0;
            }
        }

        public override CommandState CanExecuteCommand(string name)
        {
            return new CommandState(true);
        }
    }
}
