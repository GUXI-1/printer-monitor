// Settings dialog.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace PrinterMonitor
{
    internal sealed class SettingsForm : Form
    {
        private readonly AppConfig config;
        private readonly string configPath;
        private readonly CheckBox chkSnmp;
        private readonly CheckBox chkHideVirtual;
        private readonly CheckBox chkMinimize;
        private readonly CheckBox chkAutoStart;
        private readonly CheckBox chkTraffic;
        private readonly TextBox txtCommunity;
        private readonly NumericUpDown numInterval;
        private readonly NumericUpDown numTimeout;
        private readonly NumericUpDown numUi;

        public SettingsForm(AppConfig config, string configPath)
        {
            this.config = config;
            this.configPath = configPath;

            Text = "设置 - 打印机状态监视器";
            ClientSize = new Size(520, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = UiTheme.Card;
            Font = UiTheme.FontBase;

            Label title = new Label();
            title.Text = "监控设置";
            title.Font = UiTheme.FontTitle;
            title.ForeColor = UiTheme.Text;
            title.AutoSize = true;
            title.Location = new Point(24, 18);
            Controls.Add(title);

            Label hint = new Label();
            hint.Text = "修改后点击保存立即生效，配置保存在程序目录的 PrinterMonitor.ini。";
            hint.ForeColor = UiTheme.TextSecondary;
            hint.Font = UiTheme.FontSmall;
            hint.AutoSize = true;
            hint.Location = new Point(26, 48);
            Controls.Add(hint);

            chkSnmp = NewCheckBox("启用 SNMP 状态采集（读取墨粉、纸张、告警）", 84);
            chkSnmp.Checked = config.SnmpEnabled;
            Controls.Add(chkSnmp);

            Label communityLabel = NewLabel("SNMP 社区名", 128);
            Controls.Add(communityLabel);
            txtCommunity = new TextBox();
            txtCommunity.Text = config.Community;
            txtCommunity.Font = UiTheme.FontBase;
            txtCommunity.Location = new Point(190, 125);
            txtCommunity.Size = new Size(180, 26);
            Controls.Add(txtCommunity);

            Label intervalLabel = NewLabel("轮询间隔（秒）", 170);
            Controls.Add(intervalLabel);
            numInterval = NewNumeric(1, 60, Math.Max(1, config.SnmpIntervalMs / 1000), 190, 167);
            Controls.Add(numInterval);

            Label timeoutLabel = NewLabel("SNMP 超时（毫秒）", 210);
            Controls.Add(timeoutLabel);
            numTimeout = NewNumeric(200, 5000, config.SnmpTimeoutMs, 190, 207);
            numTimeout.Increment = 100;
            Controls.Add(numTimeout);

            Label uiLabel = NewLabel("界面刷新（毫秒）", 250);
            Controls.Add(uiLabel);
            numUi = NewNumeric(300, 5000, config.UiIntervalMs, 190, 247);
            numUi.Increment = 100;
            Controls.Add(numUi);

            chkHideVirtual = NewCheckBox("在列表中隐藏虚拟打印机（PDF/OneNote 等）", 296);
            chkHideVirtual.Checked = config.HideVirtual;
            Controls.Add(chkHideVirtual);

            chkMinimize = NewCheckBox("关闭窗口时最小化到系统托盘", 332);
            chkMinimize.Checked = config.MinimizeToTray;
            Controls.Add(chkMinimize);

            chkAutoStart = NewCheckBox("开机时自动启动（当前用户）", 368);
            chkAutoStart.Checked = config.AutoStart;
            Controls.Add(chkAutoStart);

            chkTraffic = NewCheckBox("启用网口流量检测（发现其他电脑的打印任务）", 404);
            chkTraffic.Checked = config.TrafficDetectionEnabled;
            Controls.Add(chkTraffic);

            Label note = new Label();
            note.Text = "提示：网络打印机需开启 SNMP 服务（多数设备默认社区名为 public）。\n"
                + "若打印机使用 WSD 端口，可在 PrinterMonitor.ini 的 [ip-override] 段中手动指定 IP。";
            note.ForeColor = UiTheme.TextFaint;
            note.Font = UiTheme.FontSmall;
            note.Location = new Point(26, 446);
            note.Size = new Size(468, 44);
            Controls.Add(note);

            FlatButton cancel = new FlatButton("取消");
            cancel.Size = new Size(88, 34);
            cancel.Location = new Point(ClientSize.Width - 24 - 88 - 10 - 100, ClientSize.Height - 24 - 34);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            FlatButton save = new FlatButton("保存");
            save.Primary = true;
            save.Size = new Size(100, 34);
            save.Location = new Point(ClientSize.Width - 24 - 100, ClientSize.Height - 24 - 34);
            save.Click += delegate { SaveAndClose(); };
            Controls.Add(save);
        }

        private CheckBox NewCheckBox(string text, int y)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.Checked = true;
            box.AutoSize = true;
            box.Font = UiTheme.FontBase;
            box.ForeColor = UiTheme.Text;
            box.Location = new Point(26, y);
            return box;
        }

        private static Label NewLabel(string text, int y)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.ForeColor = UiTheme.TextSecondary;
            label.Location = new Point(26, y + 4);
            return label;
        }

        private static NumericUpDown NewNumeric(decimal min, decimal max, decimal value, int x, int y)
        {
            NumericUpDown numeric = new NumericUpDown();
            numeric.Minimum = min;
            numeric.Maximum = max;
            numeric.Value = Math.Max(min, Math.Min(max, value));
            numeric.Font = UiTheme.FontBase;
            numeric.Location = new Point(x, y);
            numeric.Size = new Size(110, 26);
            return numeric;
        }

        private void SaveAndClose()
        {
            config.SnmpEnabled = chkSnmp.Checked;
            string community = txtCommunity.Text.Trim();
            config.Community = community.Length == 0 ? "public" : community;
            config.SnmpIntervalMs = (int)numInterval.Value * 1000;
            config.SnmpTimeoutMs = (int)numTimeout.Value;
            config.UiIntervalMs = (int)numUi.Value;
            config.HideVirtual = chkHideVirtual.Checked;
            config.MinimizeToTray = chkMinimize.Checked;
            config.AutoStart = chkAutoStart.Checked;
            config.TrafficDetectionEnabled = chkTraffic.Checked;
            config.Save(configPath);
            AutoStart.Apply(config.AutoStart);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}


