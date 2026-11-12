// Entry point: GUI mode, headless self-test mode and offscreen render mode.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PrinterMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string configPath = Path.Combine(baseDir, "PrinterMonitor.ini");
            AppConfig config = AppConfig.Load(configPath);

            try
            {
                if (args.Length >= 2 && args[0] == "--selftest")
                {
                    RunSelfTest(config, configPath, args[1]);
                    return;
                }
                if (args.Length >= 2 && args[0] == "--render")
                {
                    int tab = ParseTabArgument(args);
                    int scroll = ParseIntArgument(args, "--scroll");
                    MainForm form = new MainForm(config, configPath, true);
                    form.RenderToPng(args[1], tab, scroll);
                    return;
                }
                if (args.Length >= 2 && args[0] == "--capture")
                {
                    MainForm form = new MainForm(config, configPath, true);
                    form.CaptureLivePng(args[1]);
                    return;
                }
                if (args.Length >= 2 && args[0] == "--render-settings")
                {
                    RenderSettings(config, configPath, args[1]);
                    return;
                }
                if (args.Length >= 3 && args[0] == "--watch")
                {
                    RunWatch(config, configPath, args[1], ParseIntValue(args[2]));
                    return;
                }
                if (args.Length >= 3 && args[0] == "--renderwatch")
                {
                    MainForm watchForm = new MainForm(config, configPath, true);
                    watchForm.RenderWatch(args[1], ParseIntValue(args[2]));
                    return;
                }
                Application.Run(new MainForm(config, configPath, false));
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(Path.Combine(baseDir, "PrinterMonitor-error.log"), ex.ToString(), new UTF8Encoding(true));
                }
                catch (Exception)
                {
                }
                bool interactive = !(args.Length >= 1 && args[0].StartsWith("--", StringComparison.Ordinal));
                if (interactive)
                {
                    try
                    {
                        MessageBox.Show("程序启动失败：\n" + ex.Message + "\n\n详细信息见程序目录下的 PrinterMonitor-error.log",
                            "打印机状态监视器", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private static int ParseIntValue(string text)
        {
            int value;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        /// <summary>Headless status watch used for automated verification of state transitions.</summary>
        private static void RunWatch(AppConfig config, string configPath, string outputPath, int seconds)
        {
            if (seconds <= 0) seconds = 60;
            MonitorService service = new MonitorService(config, configPath);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("watch start " + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " seconds=" + seconds);
            try
            {
                service.Start();
                DateTime end = DateTime.Now.AddSeconds(seconds);
                DateTime nextReport = DateTime.Now.AddMilliseconds(300);
                while (DateTime.Now < end)
                {
                    MonitorSnapshot snapshot = service.Latest;
                    if (snapshot != null && snapshot.Version > 0 && DateTime.Now >= nextReport)
                    {
                        nextReport = DateTime.Now.AddMilliseconds(400);
                        PrinterStatus target = null;
                        for (int i = 0; i < snapshot.Printers.Count; i++)
                        {
                            if (!snapshot.Printers[i].IsVirtual)
                            {
                                target = snapshot.Printers[i];
                                break;
                            }
                        }
                        if (target != null)
                        {
                            sb.Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture))
                              .Append(" state=").Append(target.State)
                              .Append(" head=[").Append(target.Headline).Append(']')
                              .Append(" devPrint=").Append(target.DevicePrinting)
                              .Append(" delta=").Append(target.PrintPagesDelta)
                              .Append(" jobs=").Append(target.JobCount)
                              .Append(" spooler=").Append(target.SpoolerPrinting)
                              .Append(" netPrint=").Append(target.NetworkPrinting)
                              .Append(" netRate=").Append(target.NetworkPrintRate)
                              .Append(" pageCount=").Append(target.Snmp != null ? target.Snmp.PageCount : -1)
                              .Append(" webState=[").Append(target.Web != null ? target.Web.CurrentState : "-").Append(']')
                              .AppendLine();
                        }
                    }
                    Thread.Sleep(100);
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("watch exception: " + ex);
            }
            finally
            {
                service.Stop();
            }
            sb.AppendLine("watch end " + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(true));
        }

        private static void RenderSettings(AppConfig config, string configPath, string outputPath)
        {
            SettingsForm dialog = new SettingsForm(config, configPath);
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-20000, -20000);
            dialog.Show();
            dialog.PerformLayout();
            DateTime deadline = DateTime.Now.AddMilliseconds(600);
            while (DateTime.Now < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(30);
            }
            using (Bitmap bitmap = new Bitmap(dialog.Width, dialog.Height))
            {
                dialog.DrawToBitmap(bitmap, new Rectangle(0, 0, dialog.Width, dialog.Height));
                bitmap.Save(outputPath, System.Drawing.Imaging.ImageFormat.Png);
            }
            dialog.Close();
        }

        private static int ParseTabArgument(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--tab")
                {
                    int tab;
                    if (int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out tab)) return tab;
                }
            }
            return 0;
        }

        private static int ParseIntArgument(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    int value;
                    if (int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
                }
            }
            return 0;
        }

        private static void RunSelfTest(AppConfig config, string configPath, string outputPath)
        {
            StringBuilder sb = new StringBuilder();
            MonitorService service = new MonitorService(config, configPath);
            try
            {
                sb.AppendLine("=== PrinterMonitor self-test ===");
                sb.AppendLine("time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                sb.AppendLine("snmpEnabled=" + config.SnmpEnabled + " community=" + config.Community
                    + " interval=" + config.SnmpIntervalMs + "ms timeout=" + config.SnmpTimeoutMs + "ms"
                    + " webStatus=" + config.WebStatusEnabled);
                service.Start();

                MonitorSnapshot snapshot = null;
                DateTime deadline = DateTime.Now.AddSeconds(25);
                while (DateTime.Now < deadline)
                {
                    snapshot = service.Latest;
                    if (snapshot != null && snapshot.Version > 0) break;
                    Thread.Sleep(50);
                }
                if (snapshot == null || snapshot.Version == 0)
                {
                    sb.AppendLine("NO_SNAPSHOT");
                }
                else
                {
                    string pick = null;
                    for (int i = 0; i < snapshot.Printers.Count; i++)
                    {
                        if (!snapshot.Printers[i].IsVirtual) { pick = snapshot.Printers[i].Name; break; }
                    }
                    if (pick != null)
                    {
                        service.SelectedPrinter = pick;
                        int version = snapshot.Version;
                        DateTime deadline2 = DateTime.Now.AddSeconds(10);
                        while (DateTime.Now < deadline2)
                        {
                            snapshot = service.Latest;
                            if (snapshot.Version >= version + 1) break;
                            Thread.Sleep(50);
                        }
                    }
                    AppendReport(sb, snapshot);
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("EXCEPTION: " + ex);
            }
            finally
            {
                service.Stop();
            }
            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(true));
        }

        private static void AppendReport(StringBuilder sb, MonitorSnapshot snapshot)
        {
            sb.AppendLine("printers=" + snapshot.Printers.Count);
            for (int i = 0; i < snapshot.Printers.Count; i++)
            {
                PrinterStatus p = snapshot.Printers[i];
                sb.AppendLine();
                sb.AppendLine("[" + (i + 1) + "] " + p.Name);
                sb.AppendLine("    driver=" + p.Driver);
                sb.AppendLine("    port=" + p.Port + " ip=" + p.IpAddress + " source=" + p.IpSource);
                sb.AppendLine("    flags=0x" + p.StatusFlags.ToString("X") + " status=" + p.StatusText
                    + " jobs=" + p.JobCount + " virtual=" + p.IsVirtual + " default=" + p.IsDefault);
                sb.AppendLine("    state=" + p.State + " headline=" + p.Headline + " subline=" + p.Subline);
                sb.AppendLine("    devicePrinting=" + p.DevicePrinting + " spoolerPrinting=" + p.SpoolerPrinting
                    + " networkPrinting=" + p.NetworkPrinting + " networkRateKB=" + (p.NetworkPrintRate / 1024)
                    + " printPagesDelta=" + p.PrintPagesDelta
                    + " lastPrint=" + (p.LastPrintActivity > DateTime.MinValue ? p.LastPrintActivity.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : "-")
                    + " webState=" + (p.Web != null ? p.Web.CurrentState : "-"));
                if (!string.IsNullOrEmpty(p.Error)) sb.AppendLine("    error=" + p.Error);
                if (p.Snmp != null)
                {
                    sb.AppendLine("    snmp.responded=" + p.Snmp.Responded + " ip=" + p.Snmp.Ip
                        + " error=" + p.Snmp.Error + " pollMs=" + p.Snmp.PollDurationMs);
                    if (p.Snmp.Responded)
                    {
                        sb.AppendLine("    snmp.model=" + p.Snmp.Model + " pageCount=" + p.Snmp.PageCount
                            + " unit=" + p.Snmp.CounterUnitText + " upTimeSec=" + ((int)p.Snmp.UpTimeSec)
                            + " critical=" + p.Snmp.CriticalAlerts + " warning=" + p.Snmp.WarningAlerts);
                        sb.AppendLine("    supplies=" + p.Snmp.Supplies.Count);
                        for (int j = 0; j < p.Snmp.Supplies.Count; j++)
                        {
                            SupplyStatus s = p.Snmp.Supplies[j];
                            sb.AppendLine("      - " + s.Description + " type=" + s.TypeText + " unit=" + s.Unit
                                + " level=" + (s.Level.HasValue ? s.Level.Value.ToString(CultureInfo.InvariantCulture) : "null")
                                + " max=" + (s.MaxCapacity.HasValue ? s.MaxCapacity.Value.ToString(CultureInfo.InvariantCulture) : "null")
                                + " percent=" + (s.PercentKnown ? ((int)Math.Round(s.Percent)).ToString(CultureInfo.InvariantCulture) + "%" : "unknown")
                                + " note=" + UiTheme.SupplyNote(s));
                        }
                        sb.AppendLine("    trays=" + p.Snmp.Trays.Count);
                        for (int j = 0; j < p.Snmp.Trays.Count; j++)
                        {
                            TrayStatus t = p.Snmp.Trays[j];
                            sb.AppendLine("      - " + t.Name + " media=" + t.MediaText + " level=" + t.LevelText
                                + " note=" + UiTheme.TrayNote(t));
                        }
                        sb.AppendLine("    alerts=" + p.Snmp.Alerts.Count);
                        for (int j = 0; j < p.Snmp.Alerts.Count; j++)
                        {
                            AlertStatus a = p.Snmp.Alerts[j];
                            sb.AppendLine("      - sev=" + a.SeverityText + " code=" + a.CodeWithNumber
                                + " desc=" + a.Description + " group=" + a.GroupText);
                        }
                        sb.AppendLine("    outputTrays=" + p.Snmp.OutputTrays.Count);
                        for (int j = 0; j < p.Snmp.OutputTrays.Count; j++)
                        {
                            OutputTrayStatus tray = p.Snmp.OutputTrays[j];
                            sb.AppendLine("      - " + tray.Name + " state=" + tray.State + " summary=" + tray.SummaryText);
                        }
                        if (p.Snmp.Web != null)
                        {
                            DeviceWebStatus web = p.Snmp.Web;
                            sb.AppendLine("    web.responded=" + web.Responded + " supported=" + web.Supported
                                + " fetchMs=" + web.FetchMs + " error=" + web.Error);
                            if (web.Responded)
                            {
                                sb.AppendLine("    web.model=" + web.Model + " machineNo=" + web.MachineNumber
                                    + " state=" + web.CurrentState + " location=" + web.Location);
                                for (int j = 0; j < web.OutputTrays.Count; j++)
                                {
                                    OutputTrayStatus tray = web.OutputTrays[j];
                                    sb.AppendLine("      - webOutput: " + tray.Name + " state=" + tray.State + " full=" + tray.IsFull);
                                }
                                for (int j = 0; j < web.Consumables.Count; j++)
                                {
                                    sb.AppendLine("      - webConsumable: " + web.Consumables[j].Name + " state=" + web.Consumables[j].State);
                                }
                            }
                        }
                    }
                }
                sb.AppendLine("    jobs=" + p.Jobs.Count);
                for (int j = 0; j < p.Jobs.Count; j++)
                {
                    JobInfo job = p.Jobs[j];
                    sb.AppendLine("      - #" + job.JobId + " doc=" + job.Document + " user=" + job.User
                        + " status=" + job.StatusText + " pages=" + job.PagesPrinted + "/" + job.TotalPages);
                }
            }
        }
    }

    internal static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "PrinterStatusMonitor";

        public static void Apply(bool enabled)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return;
                    if (enabled) key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(ValueName, false);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
