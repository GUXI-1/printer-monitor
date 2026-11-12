// Main window: printer cards on the left, status tabs on the right.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PrinterMonitor
{
    internal sealed class MainForm : Form
    {
        private readonly AppConfig config;
        private readonly string configPath;
        private readonly MonitorService service;
        private readonly bool renderMode;
        private readonly System.Windows.Forms.Timer uiTimer;

        private Panel header;
        private Label lblTitle;
        private Label lblSubtitle;
        private Label lblUpdated;
        private LiveBadge liveBadge;
        private FlatButton btnRefresh;
        private FlatButton btnSettings;
        private FlatButton btnQueue;

        private Panel leftPanel;
        private Label lblPrinterCount;
        private FlowLayoutPanel cardsHost;
        private readonly List<PrinterCard> cards = new List<PrinterCard>();

        private Panel footer;
        private string footerLeft = string.Empty;
        private string footerRight = string.Empty;
        private string footerError = string.Empty;

        private Panel content;
        private Panel rightHost;
        private TabControl tabMain;
        private TabPage tabOverview;
        private TabPage tabSupplies;
        private TabPage tabTrays;
        private TabPage tabAlerts;
        private TabPage tabJobs;
        private StackPanel overviewPanel;
        private StackPanel suppliesPanel;
        private StackPanel traysPanel;
        private StackPanel alertsPanel;
        private StackPanel jobsPanel;

        private StatusBanner banner;
        private Label infoPageCountValue;
        private Label infoUptimeValue;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private bool exitRequested;

        private MonitorSnapshot snapshot;
        private int lastVersion = -1;
        private string selectedPrinter = string.Empty;
        private string tabSignature = string.Empty;
        private readonly Dictionary<string, PrinterState> lastStates = new Dictionary<string, PrinterState>();

        public MainForm(AppConfig config, string configPath, bool renderMode)
        {
            this.config = config;
            this.configPath = configPath;
            this.renderMode = renderMode;
            this.service = new MonitorService(config, configPath);

            Text = "打印机状态监视器";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1400, 860);
            MinimumSize = new Size(1120, 700);
            BackColor = UiTheme.Background;
            Font = UiTheme.FontBase;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            try
            {
                Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (appIcon != null) Icon = appIcon;
            }
            catch (Exception)
            {
            }
            FormClosing += OnFormClosing;

            BuildLayout();
            BuildHeader();
            BuildLeft();
            BuildTabs();
            BuildFooter();

            if (!renderMode) InitializeTray();

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 250;
            uiTimer.Tick += OnTimerTick;
            uiTimer.Start();

            ApplyUiInterval();
            service.Start();
        }

        public bool HasSnapshot { get { return lastVersion > 0; } }

        private void BuildLayout()
        {
            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = UiTheme.Background;

            rightHost = new Panel();
            rightHost.Dock = DockStyle.Fill;
            rightHost.BackColor = UiTheme.Background;
            rightHost.Padding = new Padding(0, 12, 14, 12);
            content.Controls.Add(rightHost);

            footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 30;
            footer.BackColor = UiTheme.Card;
            footer.Paint += OnFooterPaint;

            header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 74;
            header.BackColor = UiTheme.Card;
            header.Paint += OnHeaderPaint;

            Controls.Add(content);
            Controls.Add(footer);
            Controls.Add(header);
        }

        private void BuildHeader()
        {
            lblTitle = new Label();
            lblTitle.Text = "打印机状态监视器";
            lblTitle.Font = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold);
            lblTitle.ForeColor = UiTheme.Text;
            lblTitle.AutoSize = true;
            lblTitle.BackColor = UiTheme.Card;
            lblTitle.Location = new Point(72, 13);
            header.Controls.Add(lblTitle);

            lblSubtitle = new Label();
            lblSubtitle.Text = "Windows 打印队列 + 网络打印机 SNMP 实时状态";
            lblSubtitle.Font = UiTheme.FontSmall;
            lblSubtitle.ForeColor = UiTheme.TextSecondary;
            lblSubtitle.AutoSize = true;
            lblSubtitle.BackColor = UiTheme.Card;
            lblSubtitle.Location = new Point(74, 43);
            header.Controls.Add(lblSubtitle);

            liveBadge = new LiveBadge();
            liveBadge.Size = new Size(122, 30);
            header.Controls.Add(liveBadge);

            lblUpdated = new Label();
            lblUpdated.Text = "正在获取状态…";
            lblUpdated.Font = UiTheme.FontSmall;
            lblUpdated.ForeColor = UiTheme.TextSecondary;
            lblUpdated.TextAlign = ContentAlignment.MiddleRight;
            lblUpdated.BackColor = UiTheme.Card;
            header.Controls.Add(lblUpdated);

            btnRefresh = new FlatButton("立即刷新");
            btnRefresh.Size = new Size(96, 34);
            btnRefresh.Click += delegate { service.RefreshNow(); footerError = string.Empty; };
            header.Controls.Add(btnRefresh);

            btnSettings = new FlatButton("设置");
            btnSettings.Size = new Size(74, 34);
            btnSettings.Click += delegate { OpenSettings(); };
            header.Controls.Add(btnSettings);

            btnQueue = new FlatButton("打印队列");
            btnQueue.Size = new Size(88, 34);
            btnQueue.Click += delegate
            {
                if (!string.IsNullOrEmpty(selectedPrinter)) OpenPrinterQueue(selectedPrinter);
            };
            header.Controls.Add(btnQueue);

            header.Resize += delegate { LayoutHeaderRight(); };
            LayoutHeaderRight();
        }

        private void LayoutHeaderRight()
        {
            int x = header.Width - 20;
            btnSettings.Location = new Point(x - btnSettings.Width, 20);
            x -= btnSettings.Width + 10;
            btnQueue.Location = new Point(x - btnQueue.Width, 20);
            x -= btnQueue.Width + 10;
            btnRefresh.Location = new Point(x - btnRefresh.Width, 20);
            x -= btnRefresh.Width + 14;
            lblUpdated.Size = new Size(152, 74);
            lblUpdated.Location = new Point(x - lblUpdated.Width, 0);
            x -= lblUpdated.Width + 12;
            liveBadge.Location = new Point(x - liveBadge.Width, 22);
        }

        private void BuildLeft()
        {
            leftPanel = new Panel();
            leftPanel.Dock = DockStyle.Left;
            leftPanel.Width = 356;
            leftPanel.BackColor = UiTheme.Background;
            leftPanel.Padding = new Padding(0, 8, 0, 0);

            lblPrinterCount = new Label();
            lblPrinterCount.Text = "打印机";
            lblPrinterCount.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lblPrinterCount.ForeColor = UiTheme.Text;
            lblPrinterCount.Dock = DockStyle.Top;
            lblPrinterCount.Height = 40;
            lblPrinterCount.TextAlign = ContentAlignment.MiddleLeft;
            lblPrinterCount.Padding = new Padding(16, 0, 0, 0);
            lblPrinterCount.BackColor = UiTheme.Background;

            cardsHost = new FlowLayoutPanel();
            cardsHost.Dock = DockStyle.Fill;
            cardsHost.AutoScroll = true;
            cardsHost.FlowDirection = FlowDirection.TopDown;
            cardsHost.WrapContents = false;
            cardsHost.BackColor = UiTheme.Background;
            cardsHost.Padding = new Padding(12, 0, 12, 12);
            cardsHost.Resize += delegate { LayoutCards(); };

            leftPanel.Controls.Add(cardsHost);
            leftPanel.Controls.Add(lblPrinterCount);
            content.Controls.Add(leftPanel);
        }

        private void BuildTabs()
        {
            tabMain = new TabControl();
            tabMain.Dock = DockStyle.Fill;
            tabMain.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabMain.ItemSize = new Size(112, 38);
            tabMain.SizeMode = TabSizeMode.Fixed;
            tabMain.Padding = new Point(16, 4);
            tabMain.Font = UiTheme.FontBase;
            tabMain.DrawItem += OnTabDrawItem;
            tabMain.BackColor = UiTheme.Background;

            tabOverview = NewTabPage("概览");
            tabSupplies = NewTabPage("耗材余量");
            tabTrays = NewTabPage("纸张与托盘");
            tabAlerts = NewTabPage("告警");
            tabJobs = NewTabPage("打印任务");

            overviewPanel = NewStackPanel();
            suppliesPanel = NewStackPanel();
            traysPanel = NewStackPanel();
            alertsPanel = NewStackPanel();
            jobsPanel = NewStackPanel();
            tabOverview.Controls.Add(overviewPanel);
            tabSupplies.Controls.Add(suppliesPanel);
            tabTrays.Controls.Add(traysPanel);
            tabAlerts.Controls.Add(alertsPanel);
            tabJobs.Controls.Add(jobsPanel);

            tabMain.TabPages.Add(tabOverview);
            tabMain.TabPages.Add(tabSupplies);
            tabMain.TabPages.Add(tabTrays);
            tabMain.TabPages.Add(tabAlerts);
            tabMain.TabPages.Add(tabJobs);
            rightHost.Controls.Add(tabMain);
        }

        private static TabPage NewTabPage(string text)
        {
            TabPage page = new TabPage(text);
            page.BackColor = UiTheme.Card;
            page.Padding = new Padding(0);
            return page;
        }

        private static StackPanel NewStackPanel()
        {
            StackPanel panel = new StackPanel();
            panel.Dock = DockStyle.Fill;
            panel.ContentPadding = 20;
            panel.BackColor = UiTheme.Card;
            return panel;
        }

        private void BuildFooter()
        {
            footerLeft = "数据来源：Windows 打印后台（Spooler） · SNMP Printer MIB（RFC 3805）";
            footerRight = "版本 1.0";
        }

        private void ApplyUiInterval()
        {
            uiTimer.Interval = Math.Max(200, config.UiIntervalMs / 2);
            footerRight = "数据每 " + (config.UiIntervalMs / 1000.0).ToString("0.#") + " 秒刷新 · SNMP 每 "
                + (config.SnmpIntervalMs / 1000.0).ToString("0.#") + " 秒 · 版本 1.0";
            footer.Invalidate();
        }

        private void InitializeTray()
        {
            trayMenu = new ContextMenuStrip();
            ToolStripMenuItem showItem = new ToolStripMenuItem("打开监视器");
            showItem.Click += delegate { ShowFromTray(); };
            ToolStripMenuItem refreshItem = new ToolStripMenuItem("立即刷新");
            refreshItem.Click += delegate { service.RefreshNow(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Click += delegate
            {
                exitRequested = true;
                Shutdown();
                Close();
            };
            trayMenu.Items.Add(showItem);
            trayMenu.Items.Add(refreshItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(exitItem);

            trayIcon = new NotifyIcon();
            trayIcon.Text = "打印机状态监视器";
            Icon trayAppIcon = null;
            try { trayAppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }
            trayIcon.Icon = trayAppIcon != null ? trayAppIcon : SystemIcons.Application;
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate { ShowFromTray(); };
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            MonitorSnapshot latest = service.Latest;
            if (latest == null || latest.Version == lastVersion) return;
            lastVersion = latest.Version;
            snapshot = latest;
            try
            {
                ApplySnapshot(latest);
            }
            catch (Exception ex)
            {
                footerError = "界面刷新异常：" + ex.Message;
                footer.Invalidate();
            }
        }

        private List<PrinterStatus> VisiblePrinters(MonitorSnapshot latest)
        {
            if (!config.HideVirtual) return latest.Printers;
            List<PrinterStatus> list = new List<PrinterStatus>();
            for (int i = 0; i < latest.Printers.Count; i++)
            {
                if (!latest.Printers[i].IsVirtual) list.Add(latest.Printers[i]);
            }
            return list;
        }

        private void ApplySnapshot(MonitorSnapshot latest)
        {
            List<PrinterStatus> printers = VisiblePrinters(latest);
            lblPrinterCount.Text = "打印机 · " + printers.Count;
            lblUpdated.Text = "更新于 " + latest.Updated.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            liveBadge.Active = true;

            bool structureChanged = cards.Count != printers.Count;
            if (!structureChanged)
            {
                for (int i = 0; i < printers.Count; i++)
                {
                    if (cards[i].Data == null || cards[i].Data.Name != printers[i].Name)
                    {
                        structureChanged = true;
                        break;
                    }
                }
            }
            if (structureChanged) RebuildCards(printers);
            else
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    cards[i].Data = printers[i];
                    cards[i].Invalidate();
                }
            }

            EnsureSelection(printers);
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].Selected = cards[i].Data != null && cards[i].Data.Name == selectedPrinter;
            }

            PrinterStatus selected = FindSelected(printers);
            if (selected == null)
            {
                tabSignature = string.Empty;
                banner = null;
                ShowEmptyTabs("没有可监控的打印机", "请检查 Windows 打印机安装或关闭“隐藏虚拟打印机”选项");
            }
            else
            {
                string signature = BuildSignature(selected);
                if (signature != tabSignature)
                {
                    tabSignature = signature;
                    BuildAllTabs(selected);
                }
                else
                {
                    if (banner != null)
                    {
                        banner.Data = selected;
                        banner.Invalidate();
                    }
                    UpdateLiveInfoLabels(selected);
                }
            }

            if (latest.Error.Length > 0) footerError = latest.Error;
            else if (!string.IsNullOrEmpty(service.LastError)) footerError = service.LastError;
            else footerError = string.Empty;

            UpdateTray(latest, printers);
            footer.Invalidate();
        }

        private void RebuildCards(List<PrinterStatus> printers)
        {
            int scrollY = 0;
            try { scrollY = -cardsHost.AutoScrollPosition.Y; }
            catch (Exception) { scrollY = 0; }
            for (int i = 0; i < cards.Count; i++)
            {
                cardsHost.Controls.Remove(cards[i]);
                cards[i].Dispose();
            }
            cards.Clear();
            for (int i = 0; i < printers.Count; i++)
            {
                PrinterStatus printer = printers[i];
                PrinterCard card = new PrinterCard();
                card.Data = printer;
                card.Height = 104;
                card.Click += delegate(object sender, EventArgs e)
                {
                    PrinterCard clicked = (PrinterCard)sender;
                    if (clicked.Data != null) SelectPrinter(clicked.Data.Name);
                };
                card.DoubleClick += delegate(object sender, EventArgs e)
                {
                    PrinterCard clicked = (PrinterCard)sender;
                    if (clicked.Data != null) OpenPrinterQueue(clicked.Data.Name);
                };
                cards.Add(card);
                cardsHost.Controls.Add(card);
            }
            LayoutCards();
            if (scrollY > 0)
            {
                try { cardsHost.AutoScrollPosition = new Point(0, scrollY); }
                catch (Exception) { }
            }
        }

        private void LayoutCards()
        {
            int width = cardsHost.ClientSize.Width - cardsHost.Padding.Horizontal - 4;
            if (width < 200) width = 200;
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].Width = width;
            }
        }

        private void EnsureSelection(List<PrinterStatus> printers)
        {
            if (selectedPrinter.Length > 0)
            {
                for (int i = 0; i < printers.Count; i++)
                {
                    if (printers[i].Name == selectedPrinter) return;
                }
            }
            PrinterStatus pick = null;
            for (int i = 0; i < printers.Count; i++)
            {
                if (!printers[i].IsVirtual) { pick = printers[i]; break; }
            }
            if (pick == null && printers.Count > 0) pick = printers[0];
            selectedPrinter = pick == null ? string.Empty : pick.Name;
            service.SelectedPrinter = selectedPrinter;
            tabSignature = string.Empty;
        }

        private void UpdateLiveInfoLabels(PrinterStatus p)
        {
            if (p == null || p.Snmp == null || !p.Snmp.Responded) return;
            if (infoPageCountValue != null)
            {
                infoPageCountValue.Text = p.Snmp.PageCount > 0
                    ? p.Snmp.PageCount.ToString("N0", CultureInfo.InvariantCulture) + " " + p.Snmp.CounterUnitText
                    : "—";
                infoPageCountValue.Invalidate();
            }
            if (infoUptimeValue != null)
            {
                infoUptimeValue.Text = p.Snmp.UpTimeText;
                infoUptimeValue.Invalidate();
            }
        }

        private PrinterStatus FindSelected(List<PrinterStatus> printers)
        {
            for (int i = 0; i < printers.Count; i++)
            {
                if (printers[i].Name == selectedPrinter) return printers[i];
            }
            return null;
        }

        private void SelectPrinter(string name)
        {
            if (string.IsNullOrEmpty(name) || name == selectedPrinter) return;
            selectedPrinter = name;
            service.SelectedPrinter = name;
            tabSignature = string.Empty;
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].Selected = cards[i].Data != null && cards[i].Data.Name == name;
            }
            if (snapshot != null)
            {
                PrinterStatus selected = FindSelected(VisiblePrinters(snapshot));
                if (selected != null)
                {
                    tabSignature = BuildSignature(selected);
                    BuildAllTabs(selected, true);
                }
            }
        }

        private void OpenPrinterQueue(string name)
        {
            try
            {
                Process.Start("rundll32.exe", "printui.dll,PrintUIEntry /o /n \"" + name + "\"");
            }
            catch (Exception)
            {
            }
        }

        private string BuildSignature(PrinterStatus p)
        {
            StringBuilder sb = new StringBuilder(512);
            sb.Append(p.Name).Append('|').Append(p.State).Append('|').Append(p.Headline).Append('|')
              .Append(p.Subline).Append('|').Append(p.StatusText).Append('|').Append(p.JobCount).Append('|')
              .Append(p.Error).Append('|').Append(p.IpAddress).Append('|').Append(p.IsDefault).Append('|');
            if (p.Snmp != null)
            {
                sb.Append(p.Snmp.Responded).Append('|').Append(p.Snmp.Error).Append('|').Append(p.Snmp.Model)
                  .Append('|').Append(p.Snmp.CriticalAlerts).Append('|').Append(p.Snmp.WarningAlerts).Append('|');
                for (int i = 0; i < p.Snmp.Supplies.Count; i++)
                {
                    SupplyStatus s = p.Snmp.Supplies[i];
                    sb.Append(s.Description).Append(',').Append(s.Level).Append(',').Append(s.MaxCapacity).Append(',').Append(s.Unit).Append(';');
                }
                for (int i = 0; i < p.Snmp.Trays.Count; i++)
                {
                    TrayStatus t = p.Snmp.Trays[i];
                    sb.Append(t.Name).Append(',').Append(t.Level).Append(',').Append(t.MaxCapacity).Append(',').Append(t.MediaName).Append(';');
                }
                for (int i = 0; i < p.Snmp.Alerts.Count; i++)
                {
                    AlertStatus a = p.Snmp.Alerts[i];
                    sb.Append(a.Index).Append(',').Append(a.Severity).Append(',').Append(a.Code).Append(';');
                }
            }
            for (int i = 0; i < p.Jobs.Count; i++)
            {
                JobInfo job = p.Jobs[i];
                sb.Append(job.JobId).Append(',').Append(job.StatusFlags).Append(',').Append(job.PagesPrinted).Append(';');
            }
            DeviceWebStatus web = p.Web;
            if (web != null)
            {
                sb.Append("W:").Append(web.Responded).Append('|').Append(web.Supported).Append('|')
                  .Append(web.CurrentState).Append('|').Append(web.Error).Append('|');
                for (int i = 0; i < web.OutputTrays.Count; i++)
                {
                    sb.Append(web.OutputTrays[i].Name).Append(',').Append(web.OutputTrays[i].State)
                      .Append(',').Append(web.OutputTrays[i].IsFull).Append(';');
                }
                for (int i = 0; i < web.Consumables.Count; i++)
                {
                    sb.Append(web.Consumables[i].Name).Append(',').Append(web.Consumables[i].State).Append(';');
                }
            }
            MonitorSnapshot current = snapshot;
            if (current != null)
            {
                sb.Append("Q:");
                for (int i = 0; i < current.Printers.Count; i++)
                {
                    PrinterStatus queuePrinter = current.Printers[i];
                    sb.Append(queuePrinter.Name).Append(':');
                    for (int j = 0; j < queuePrinter.Jobs.Count; j++)
                    {
                        JobInfo job = queuePrinter.Jobs[j];
                        sb.Append(job.JobId).Append(',').Append(job.StatusFlags).Append(';');
                    }
                }
            }
            return sb.ToString();
        }

        private void BuildAllTabs(PrinterStatus p)
        {
            BuildAllTabs(p, false);
        }

        private void BuildAllTabs(PrinterStatus p, bool resetScroll)
        {
            int overviewScroll = resetScroll ? 0 : CaptureScroll(overviewPanel);
            int suppliesScroll = resetScroll ? 0 : CaptureScroll(suppliesPanel);
            int traysScroll = resetScroll ? 0 : CaptureScroll(traysPanel);
            int alertsScroll = resetScroll ? 0 : CaptureScroll(alertsPanel);
            int jobsScroll = resetScroll ? 0 : CaptureScroll(jobsPanel);

            BuildOverview(p);
            BuildSupplies(p);
            BuildTrays(p);
            BuildAlerts(p);
            BuildJobs(p);

            RestoreScroll(overviewPanel, overviewScroll);
            RestoreScroll(suppliesPanel, suppliesScroll);
            RestoreScroll(traysPanel, traysScroll);
            RestoreScroll(alertsPanel, alertsScroll);
            RestoreScroll(jobsPanel, jobsScroll);

            int alertCount = BuildWebAlerts(p).Count;
            if (p.Snmp != null) alertCount += p.Snmp.Alerts.Count;
            tabAlerts.Text = alertCount > 0 ? "告警 (" + alertCount + ")" : "告警";
            int jobsTotal = 0;
            MonitorSnapshot current = snapshot;
            if (current != null)
            {
                for (int i = 0; i < current.Printers.Count; i++) jobsTotal += current.Printers[i].Jobs.Count;
            }
            tabJobs.Text = jobsTotal > 0 ? "打印任务 (" + jobsTotal + ")" : "打印任务";
        }

        private static int CaptureScroll(StackPanel panel)
        {
            if (panel == null) return 0;
            try
            {
                int y = -panel.AutoScrollPosition.Y;
                return y > 0 ? y : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void RestoreScroll(StackPanel panel, int y)
        {
            if (panel == null || y <= 0) return;
            try
            {
                int max = panel.VerticalScroll.Maximum - panel.VerticalScroll.LargeChange + 1;
                if (max < 0) max = 0;
                if (y > max) y = max;
                if (y > 0) panel.AutoScrollPosition = new Point(0, y);
            }
            catch (Exception)
            {
            }
        }

        private void ShowEmptyTabs(string title, string detail)
        {
            overviewPanel.ClearRows();
            suppliesPanel.ClearRows();
            traysPanel.ClearRows();
            alertsPanel.ClearRows();
            jobsPanel.ClearRows();
            EmptyState empty = new EmptyState();
            empty.SetText(title, detail);
            overviewPanel.AddRow(empty);
            overviewPanel.Reflow();
            suppliesPanel.AddRow(NewEmpty(title, detail));
            suppliesPanel.Reflow();
            traysPanel.AddRow(NewEmpty(title, detail));
            traysPanel.Reflow();
            alertsPanel.AddRow(NewEmpty(title, detail));
            alertsPanel.Reflow();
            jobsPanel.AddRow(NewEmpty(title, detail));
            jobsPanel.Reflow();
        }

        private static EmptyState NewEmpty(string title, string detail)
        {
            EmptyState empty = new EmptyState();
            empty.SetText(title, detail);
            return empty;
        }

        private static void AddSection(StackPanel panel, string text)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = UiTheme.FontBig;
            label.ForeColor = UiTheme.Text;
            label.Height = 32;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.BackColor = UiTheme.Card;
            label.AutoEllipsis = true;
            panel.AddRow(label);
        }

        private static void AddInfoLine(StackPanel panel, string text)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = UiTheme.FontBase;
            label.ForeColor = UiTheme.TextSecondary;
            label.Height = 26;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.BackColor = UiTheme.Card;
            label.AutoEllipsis = true;
            panel.AddRow(label);
        }

        private static string Safe(string text)
        {
            return string.IsNullOrEmpty(text) ? "—" : text;
        }

        private void BuildOverview(PrinterStatus p)
        {
            overviewPanel.ClearRows();
            banner = new StatusBanner();
            banner.Height = 92;
            banner.Data = p;
            overviewPanel.AddRow(banner);

            AddSection(overviewPanel, "基本信息");
            overviewPanel.AddRow(BuildInfoGrid(p));

            AddSection(overviewPanel, "耗材余量");
            bool hasSupplies = false;
            if (p.Snmp != null && p.Snmp.Responded)
            {
                for (int i = 0; i < p.Snmp.Supplies.Count; i++)
                {
                    SupplyStatus s = p.Snmp.Supplies[i];
                    if (s.Type != 3 && s.Type != 4) continue;
                    ConsumableRow row = new ConsumableRow(false);
                    row.Data = s;
                    row.Height = 58;
                    overviewPanel.AddRow(row);
                    hasSupplies = true;
                }
            }
            if (!hasSupplies) AddInfoLine(overviewPanel, SnmpMissingText(p));

            AddSection(overviewPanel, "纸盒状态");
            bool hasTrays = false;
            if (p.Snmp != null && p.Snmp.Responded)
            {
                for (int i = 0; i < p.Snmp.Trays.Count && i < 4; i++)
                {
                    TrayStatus t = p.Snmp.Trays[i];
                    if (t.Type == 2) continue; // skip auto-select pseudo tray in overview
                    TrayRow row = new TrayRow();
                    row.Data = t;
                    row.Height = 62;
                    overviewPanel.AddRow(row);
                    hasTrays = true;
                }
            }
            if (!hasTrays) AddInfoLine(overviewPanel, SnmpMissingText(p));

            AddSection(overviewPanel, "输出托盘（出纸）");
            List<OutputTrayStatus> overviewTrays = BuildOutputTrayRows(overviewPanel, p);
            if (overviewTrays.Count == 0)
            {
                AddInfoLine(overviewPanel, "设备未提供输出托盘状态（SNMP prtOutputTable 无数据，设备网页也未提供）");
            }

            AddSection(overviewPanel, "当前告警");
            List<AlertStatus> overviewAlerts = CombinedAlerts(p);
            if (overviewAlerts.Count > 0)
            {
                int shown = Math.Min(3, overviewAlerts.Count);
                for (int i = 0; i < shown; i++)
                {
                    AlertRow row = new AlertRow();
                    row.SetData(overviewAlerts[i], p.Snmp);
                    row.Height = 54;
                    overviewPanel.AddRow(row);
                }
                if (overviewAlerts.Count > shown)
                    AddInfoLine(overviewPanel, "还有 " + (overviewAlerts.Count - shown) + " 条告警，请打开「告警」标签页查看");
            }
            else
            {
                bool anyResponded = (p.Snmp != null && p.Snmp.Responded) || (p.Web != null && p.Web.Responded);
                AddInfoLine(overviewPanel, anyResponded ? "没有活动告警" : SnmpMissingText(p));
            }

            overviewPanel.Reflow();
        }

        private static string SnmpMissingText(PrinterStatus p)
        {
            if (p.IsVirtual) return "虚拟打印机不产生物理状态数据";
            if (p.Snmp == null) return string.IsNullOrEmpty(p.IpAddress) ? "未识别到网络地址，无法读取 SNMP 状态" : "SNMP 数据暂未获取";
            if (!p.Snmp.Responded) return "SNMP 无响应：" + p.Snmp.Error;
            return "设备未提供该项数据";
        }

        private TableLayoutPanel BuildInfoGrid(PrinterStatus p)
        {
            infoPageCountValue = null;
            infoUptimeValue = null;
            int pageCountRow = -1;
            int uptimeRow = -1;
            List<string[]> pairs = new List<string[]>();
            pairs.Add(new string[] { "端口", Safe(p.Port), "网络地址", Safe(p.IpAddress) });
            pairs.Add(new string[] { "驱动", Safe(p.Driver), "默认打印机", p.IsDefault ? "是" : "否" });
            pairs.Add(new string[] { "系统状态", Safe(p.StatusText), "队列任务", p.JobCount + " 个" });
            if (p.Snmp != null && p.Snmp.Responded)
            {
                pairs.Add(new string[] { "SNMP 型号", Safe(p.Snmp.Model), "总印量", p.Snmp.PageCount > 0 ? p.Snmp.PageCount.ToString("N0", CultureInfo.InvariantCulture) + " " + p.Snmp.CounterUnitText : "—" });
                pageCountRow = pairs.Count - 1;
                pairs.Add(new string[] { "SNMP 状态", p.Snmp.OverallText, "已开机", p.Snmp.UpTimeText });
                uptimeRow = pairs.Count - 1;
                if (!string.IsNullOrEmpty(p.Snmp.SysName)) pairs.Add(new string[] { "设备名称", p.Snmp.SysName, "社区名", p.Snmp.Community });
            }
            else
            {
                pairs.Add(new string[] { "SNMP 状态", p.Snmp == null ? "未启用" : "无响应", "数据来源", p.IsVirtual ? "虚拟打印机" : "Windows 打印后台" });
            }
            DeviceWebStatus infoWeb = p.Web;
            if (infoWeb != null && infoWeb.Responded && infoWeb.Supported)
            {
                if (!string.IsNullOrEmpty(infoWeb.CurrentState))
                {
                    pairs.Add(new string[] { "设备状态", infoWeb.CurrentState, "输出托盘", string.IsNullOrEmpty(infoWeb.OutputTraySummary) ? "—" : infoWeb.OutputTraySummary });
                }
                else if (!string.IsNullOrEmpty(infoWeb.OutputTraySummary))
                {
                    pairs.Add(new string[] { "输出托盘", infoWeb.OutputTraySummary, "设备网页", "已读取" });
                }
            }
            if (!string.IsNullOrEmpty(p.ServerName)) pairs.Add(new string[] { "共享服务器", p.ServerName, "备注", Safe(p.Comment) });
            else if (!string.IsNullOrEmpty(p.Comment)) pairs.Add(new string[] { "备注", p.Comment, "位置", Safe(p.Location) });
            if (!string.IsNullOrEmpty(p.Error)) pairs.Add(new string[] { "读取提示", p.Error, string.Empty, string.Empty });

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.ColumnCount = 4;
            grid.RowCount = pairs.Count;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            grid.Height = pairs.Count * 27 + 6;
            grid.BackColor = UiTheme.Card;
            for (int r = 0; r < pairs.Count; r++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 27f));
                for (int c = 0; c < 4; c++)
                {
                    Label cell = new Label();
                    cell.Text = pairs[r][c];
                    cell.AutoSize = false;
                    cell.Dock = DockStyle.Fill;
                    cell.TextAlign = ContentAlignment.MiddleLeft;
                    cell.Font = c % 2 == 0 ? UiTheme.FontBase : UiTheme.FontBase;
                    cell.ForeColor = c % 2 == 0 ? UiTheme.TextSecondary : UiTheme.Text;
                    cell.AutoEllipsis = true;
                    cell.BackColor = UiTheme.Card;
                    grid.Controls.Add(cell, c, r);
                    if (r == pageCountRow && c == 3) infoPageCountValue = cell;
                    if (r == uptimeRow && c == 3) infoUptimeValue = cell;
                }
            }
            return grid;
        }

        private void BuildSupplies(PrinterStatus p)
        {
            suppliesPanel.ClearRows();
            AddSection(suppliesPanel, "耗材与维护单元");
            if (p.Snmp == null || !p.Snmp.Responded)
            {
                AddInfoLine(suppliesPanel, SnmpMissingText(p));
                suppliesPanel.Reflow();
                return;
            }
            if (p.Snmp.Supplies.Count == 0)
            {
                AddInfoLine(suppliesPanel, "设备未上报耗材数据");
                DeviceWebStatus webFallback = p.Web;
                if (webFallback != null && webFallback.Responded && webFallback.Consumables.Count > 0)
                {
                    AddInfoLine(suppliesPanel, "以下为设备网页提供的耗材状态：");
                    for (int i = 0; i < webFallback.Consumables.Count; i++)
                    {
                        WebConsumableStatus consumable = webFallback.Consumables[i];
                        SimpleRow row = new SimpleRow();
                        row.Height = 48;
                        bool warning = consumable.State.IndexOf("0%", StringComparison.Ordinal) >= 0
                            || consumable.State.IndexOf("空", StringComparison.Ordinal) >= 0
                            || consumable.State.IndexOf("不足", StringComparison.Ordinal) >= 0;
                        row.SetData(consumable.Name, consumable.State, "来源：设备网页", false, warning);
                        suppliesPanel.AddRow(row);
                    }
                }
            }
            for (int i = 0; i < p.Snmp.Supplies.Count; i++)
            {
                ConsumableRow row = new ConsumableRow(true);
                row.Data = p.Snmp.Supplies[i];
                row.Height = 58;
                suppliesPanel.AddRow(row);
            }
            AddInfoLine(suppliesPanel, "数据来源：SNMP Printer MIB（RFC 3805）prtMarkerSuppliesTable · 每 "
                + (int)Math.Round(config.SnmpIntervalMs / 1000.0) + " 秒刷新");
            suppliesPanel.Reflow();
        }

        private void BuildTrays(PrinterStatus p)
        {
            traysPanel.ClearRows();
            AddSection(traysPanel, "纸盒与进纸器");
            if (p.Snmp == null || !p.Snmp.Responded)
            {
                AddInfoLine(traysPanel, SnmpMissingText(p));
                traysPanel.Reflow();
                return;
            }
            if (p.Snmp.Trays.Count == 0) AddInfoLine(traysPanel, "设备未上报纸盒数据");
            for (int i = 0; i < p.Snmp.Trays.Count; i++)
            {
                TrayRow row = new TrayRow();
                row.Data = p.Snmp.Trays[i];
                row.Height = 62;
                traysPanel.AddRow(row);
            }
            AddInfoLine(traysPanel, "数据来源：SNMP Printer MIB prtInputTable · 余量百分比由当前纸张数与纸盒容量换算");

            AddSection(traysPanel, "输出托盘（出纸）");
            List<OutputTrayStatus> outputTrays = BuildOutputTrayRows(traysPanel, p);
            if (outputTrays.Count == 0)
            {
                AddInfoLine(traysPanel, p.Web != null && p.Web.Responded
                    ? "设备网页未提供输出托盘状态"
                    : "设备未提供输出托盘信息（SNMP prtOutputTable 无数据；Sharp 设备可由网页状态页补充）");
            }
            AddInfoLine(traysPanel, "说明：中央托盘等出纸托盘由设备网页或 SNMP 输出托盘表提供，堆满时以红色「已满」提示并计入告警。");
            traysPanel.Reflow();
        }

        private static List<AlertStatus> SortAlerts(List<AlertStatus> alerts)
        {
            List<AlertStatus> sorted = new List<AlertStatus>(alerts);
            sorted.Sort(delegate(AlertStatus a, AlertStatus b)
            {
                int sa = a.IsCritical ? 0 : (a.IsWarning ? 1 : 2);
                int sb = b.IsCritical ? 0 : (b.IsWarning ? 1 : 2);
                if (sa != sb) return sa - sb;
                return string.Compare(a.Index, b.Index, StringComparison.Ordinal);
            });
            return sorted;
        }

        /// <summary>Alerts derived from the device web pages (output tray full, device state).</summary>
        private static List<AlertStatus> BuildWebAlerts(PrinterStatus p)
        {
            List<AlertStatus> list = new List<AlertStatus>();
            DeviceWebStatus web = p.Web;
            if (web == null || !web.Responded) return list;

            bool snmpTrayAlert = false;
            if (p.Snmp != null)
            {
                for (int i = 0; i < p.Snmp.Alerts.Count; i++)
                {
                    if (p.Snmp.Alerts[i].Code == 903) { snmpTrayAlert = true; break; }
                }
            }
            List<OutputTrayStatus> trays = p.OutputTrayList();
            for (int i = 0; i < trays.Count; i++)
            {
                if (!trays[i].IsFull) continue;
                if (snmpTrayAlert) continue;
                AlertStatus alert = new AlertStatus();
                alert.Index = "web.out." + i;
                alert.Severity = 3;
                alert.SeverityText = "严重";
                alert.GroupText = "输出托盘";
                alert.CodeText = "设备网页";
                alert.Code = 0;
                alert.Description = trays[i].Name + "已满";
                list.Add(alert);
            }
            if (web.Supported && !web.StateLooksNormal && !string.IsNullOrEmpty(web.CurrentState))
            {
                AlertStatus alert = new AlertStatus();
                alert.Index = "web.state";
                alert.Severity = 4;
                alert.SeverityText = "警告";
                alert.GroupText = "设备网页";
                alert.CodeText = "设备状态";
                alert.Code = 0;
                alert.Description = "设备状态：" + web.CurrentState;
                list.Add(alert);
            }
            return list;
        }

        private static List<AlertStatus> CombinedAlerts(PrinterStatus p)
        {
            List<AlertStatus> list = BuildWebAlerts(p);
            if (p.Snmp != null) list.AddRange(SortAlerts(p.Snmp.Alerts));
            return list;
        }

        private static void AddSubHeader(StackPanel panel, string text, bool highlight)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = UiTheme.FontBold;
            label.ForeColor = highlight ? UiTheme.Accent : UiTheme.TextSecondary;
            label.Height = 30;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.BackColor = UiTheme.Card;
            label.AutoEllipsis = true;
            panel.AddRow(label);
        }

        private static List<OutputTrayStatus> BuildOutputTrayRows(StackPanel panel, PrinterStatus p)
        {
            List<OutputTrayStatus> outputTrays = p.OutputTrayList();
            for (int i = 0; i < outputTrays.Count; i++)
            {
                OutputTrayStatus tray = outputTrays[i];
                SimpleRow row = new SimpleRow();
                row.Height = 48;
                bool warning = !tray.IsFull && tray.PercentKnown && tray.PercentFull >= 85;
                string state = tray.IsFull ? "已满" : (tray.PercentKnown ? tray.SummaryText : (string.IsNullOrEmpty(tray.State) ? "未知" : tray.State));
                string detail = tray.FromWeb ? "来源：设备网页（Sharp 输出托盘状态）" : "来源：SNMP Printer MIB prtOutputTable";
                row.SetData(tray.Name, state, detail, tray.IsFull, warning);
                panel.AddRow(row);
            }
            return outputTrays;
        }

        private void BuildAlerts(PrinterStatus p)
        {
            alertsPanel.ClearRows();
            AddSection(alertsPanel, "活动告警");
            List<AlertStatus> combined = CombinedAlerts(p);
            if (combined.Count == 0)
            {
                bool anyResponded = (p.Snmp != null && p.Snmp.Responded) || (p.Web != null && p.Web.Responded);
                AddInfoLine(alertsPanel, anyResponded ? "没有活动告警" : SnmpMissingText(p));
            }
            for (int i = 0; i < combined.Count; i++)
            {
                AlertRow row = new AlertRow();
                row.SetData(combined[i], p.Snmp);
                row.Height = 54;
                alertsPanel.AddRow(row);
            }
            AddInfoLine(alertsPanel, "告警来源：SNMP Printer MIB prtAlertTable + 设备网页状态（出纸托盘 / 设备状态）；告警时间按设备开机时长换算");
            alertsPanel.Reflow();
        }

        private void BuildJobs(PrinterStatus selected)
        {
            jobsPanel.ClearRows();
            AddSection(jobsPanel, "打印队列（全部打印机）");
            MonitorSnapshot current = snapshot;
            int total = 0;
            if (current != null)
            {
                List<PrinterStatus> ordered = new List<PrinterStatus>();
                if (selected != null) ordered.Add(selected);
                for (int i = 0; i < current.Printers.Count; i++)
                {
                    PrinterStatus printer = current.Printers[i];
                    if (selected != null && printer.Name == selected.Name) continue;
                    if (printer.Jobs.Count > 0) ordered.Add(printer);
                }
                for (int i = 0; i < ordered.Count; i++)
                {
                    PrinterStatus printer = ordered[i];
                    if (printer.Jobs.Count == 0) continue;
                    bool isSelected = selected != null && printer.Name == selected.Name;
                    AddSubHeader(jobsPanel, printer.Name + " · 队列 " + printer.Jobs.Count + (isSelected ? "（当前选中）" : string.Empty), isSelected);
                    for (int j = 0; j < printer.Jobs.Count; j++)
                    {
                        JobRow row = new JobRow();
                        row.Data = printer.Jobs[j];
                        row.Height = 56;
                        jobsPanel.AddRow(row);
                    }
                    total += printer.Jobs.Count;
                }
            }
            if (total == 0)
            {
                AddInfoLine(jobsPanel, "所有打印机的队列都为空。提交打印任务后会实时出现在这里。");
            }
            AddInfoLine(jobsPanel, "数据来源：Windows 打印后台 EnumJobs（与系统「打印机队列」窗口一致）。双击左侧打印机卡片或点击右上角「打印队列」可打开系统队列。");
            AddInfoLine(jobsPanel, "说明：设备自带的网页作业列表需要管理员登录，程序读取并展示的是 Windows 打印后台中该打印机的真实队列。");
            jobsPanel.Reflow();
        }

        private void UpdateTray(MonitorSnapshot latest, List<PrinterStatus> printers)
        {
            if (trayIcon == null) return;
            int attention = 0;
            string firstTransition = null;
            for (int i = 0; i < printers.Count; i++)
            {
                PrinterStatus p = printers[i];
                if (p.IsVirtual) continue;
                if (p.NeedsAttention) attention++;
                PrinterState oldState;
                bool hasOld = lastStates.TryGetValue(p.Name, out oldState);
                bool wasAttention = hasOld && (oldState == PrinterState.Error || oldState == PrinterState.Offline || oldState == PrinterState.Warning);
                if (hasOld && !wasAttention && p.NeedsAttention && firstTransition == null)
                {
                    firstTransition = p.Name + "：" + p.Headline;
                    if (!string.IsNullOrEmpty(p.Subline)) firstTransition += "（" + p.Subline + "）";
                }
                lastStates[p.Name] = p.State;
            }
            trayIcon.Text = attention > 0
                ? "打印机状态：" + attention + " 台需要处理"
                : "打印机状态：正常";
            if (trayIcon.Text.Length > 63) trayIcon.Text = trayIcon.Text.Substring(0, 63);
            if (firstTransition != null)
            {
                try
                {
                    trayIcon.ShowBalloonTip(5000, "打印机状态提醒", firstTransition, ToolTipIcon.Warning);
                }
                catch (Exception)
                {
                }
            }
        }

        private void OnHeaderPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillRectangle(brush, header.ClientRectangle);
            using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(20f, 18f, 38f, 38f), 10f))
            using (SolidBrush brush = new SolidBrush(UiTheme.Accent))
            {
                g.FillPath(brush, path);
            }
            UiTheme.DrawPrinterGlyph(g, new RectangleF(28f, 24f, 22f, 25f), Color.White);
        }

        private void OnFooterPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillRectangle(brush, footer.ClientRectangle);
            using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawLine(pen, 0, 0, footer.Width, 0);
            UiTheme.DrawText(g, footerLeft, UiTheme.FontSmall, new Rectangle(16, 0, footer.Width / 2, footer.Height),
                UiTheme.TextFaint, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            string right = string.IsNullOrEmpty(footerError) ? footerRight : "⚠ " + footerError;
            Color color = string.IsNullOrEmpty(footerError) ? UiTheme.TextFaint : UiTheme.RedDark;
            UiTheme.DrawText(g, right, UiTheme.FontSmall, new Rectangle(footer.Width / 2, 0, footer.Width / 2 - 16, footer.Height),
                color, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private void OnTabDrawItem(object sender, DrawItemEventArgs e)
        {
            TabControl tab = (TabControl)sender;
            bool selected = e.Index == tab.SelectedIndex;
            Rectangle rect = e.Bounds;
            using (SolidBrush brush = new SolidBrush(selected ? UiTheme.Card : Color.FromArgb(235, 238, 243)))
            {
                e.Graphics.FillRectangle(brush, rect);
            }
            if (selected)
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Accent))
                {
                    e.Graphics.FillRectangle(brush, rect.X + 14, rect.Bottom - 3, rect.Width - 28, 3);
                }
            }
            TabPage page = tab.TabPages[e.Index];
            UiTheme.DrawText(e.Graphics, page.Text, selected ? UiTheme.FontBold : UiTheme.FontBase, rect,
                selected ? UiTheme.Accent : UiTheme.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        private void OpenSettings()
        {
            using (SettingsForm dialog = new SettingsForm(config, configPath))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }
            service.Stop();
            ApplyUiInterval();
            service.RefreshNow();
            service.Start();
            lastVersion = -1;
            tabSignature = string.Empty;
            footerError = string.Empty;
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!exitRequested && config.MinimizeToTray && e.CloseReason == CloseReason.UserClosing && trayIcon != null)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            Shutdown();
        }

        public void Shutdown()
        {
            exitRequested = true;
            if (uiTimer != null) uiTimer.Stop();
            service.Dispose();
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (header != null) LayoutHeaderRight();
            if (cardsHost != null) LayoutCards();
        }

        public void SelectTab(int index)
        {
            if (index >= 0 && index < tabMain.TabPages.Count) tabMain.SelectedIndex = index;
        }

        /// <summary>Offscreen screenshot used for automated UI verification.</summary>
        public void RenderToPng(string path, int tabIndex)
        {
            RenderToPng(path, tabIndex, 0);
        }

        public void RenderToPng(string path, int tabIndex, int scrollY)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-20000, -20000);
            ShowInTaskbar = false;
            Show();
            try
            {
                PumpUntilData();
                SelectTab(tabIndex);
                PumpFor(1.5);
                if (scrollY > 0 && tabIndex == 0)
                {
                    overviewPanel.AutoScrollPosition = new Point(0, scrollY);
                    Application.DoEvents();
                    PrinterStatus selected = FindSelected(VisiblePrinters(service.Latest));
                    if (selected != null) BuildAllTabs(selected);
                    Application.DoEvents();
                    PumpFor(0.3);
                }
                PerformLayout();
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
                    bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            finally
            {
                Shutdown();
                Close();
            }
        }

        /// <summary>Captures an offscreen screenshot every second for automated verification.</summary>
        public void RenderWatch(string directory, int seconds)
        {
            Directory.CreateDirectory(directory);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-20000, -20000);
            ShowInTaskbar = false;
            Show();
            try
            {
                PumpUntilData();
                DateTime end = DateTime.Now.AddSeconds(seconds <= 0 ? 60 : seconds);
                DateTime next = DateTime.Now;
                int index = 0;
                while (DateTime.Now < end)
                {
                    Application.DoEvents();
                    if (DateTime.Now >= next)
                    {
                        next = DateTime.Now.AddSeconds(1);
                        using (Bitmap bitmap = new Bitmap(Width, Height))
                        {
                            DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
                            bitmap.Save(Path.Combine(directory, "frame_" + index.ToString("000") + "_"
                                + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture) + ".png"),
                                System.Drawing.Imaging.ImageFormat.Png);
                        }
                        index++;
                    }
                    Thread.Sleep(40);
                }
            }
            finally
            {
                Shutdown();
                Close();
            }
        }

        /// <summary>Captures the real on-screen window (automated verification).</summary>
        public void CaptureLivePng(string path)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(30, 30);
            ShowInTaskbar = true;
            Show();
            try
            {
                PumpUntilData();
                PumpFor(2.0);
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(Width, Height))
                {
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                    {
                        IntPtr hdc = graphics.GetHdc();
                        bool printed = false;
                        try { printed = PrintWindow(Handle, hdc, 2); }
                        catch (Exception) { printed = false; }
                        finally { graphics.ReleaseHdc(hdc); }
                        if (!printed)
                        {
                            graphics.CopyFromScreen(Left, Top, 0, 0, new Size(Width, Height));
                        }
                    }
                    bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            finally
            {
                Shutdown();
                Close();
            }
        }

        private void PumpUntilData()
        {
            DateTime deadline = DateTime.Now.AddSeconds(20);
            while (DateTime.Now < deadline && !HasSnapshot)
            {
                Application.DoEvents();
                Thread.Sleep(30);
            }
        }

        private void PumpFor(double seconds)
        {
            DateTime deadline = DateTime.Now.AddSeconds(seconds);
            while (DateTime.Now < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(30);
            }
        }

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    }
}




