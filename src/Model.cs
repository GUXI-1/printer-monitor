// Shared data model, status-flag mapping and configuration.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PrinterMonitor
{
    internal enum PrinterState
    {
        Unknown = 0,
        Ready = 1,
        Printing = 2,
        Warning = 3,
        Error = 4,
        Offline = 5,
        Virtual = 6
    }

    internal sealed class SupplyStatus
    {
        public string Index = string.Empty;
        public int Class;
        public int Type;
        public int Unit;
        public string Description = string.Empty;
        public string TypeText = string.Empty;
        public int? Level;
        public int? MaxCapacity;

        public bool PercentKnown;
        public double Percent;

        public void Compute()
        {
            Percent = 0;
            PercentKnown = false;
            if (!Level.HasValue || Level.Value < 0) return;
            if (Unit == 19) // percent
            {
                Percent = Math.Max(0, Math.Min(100, Level.Value));
                PercentKnown = true;
            }
            else if (MaxCapacity.HasValue && MaxCapacity.Value > 0)
            {
                Percent = Math.Max(0, Math.Min(100, 100.0 * Level.Value / MaxCapacity.Value));
                PercentKnown = true;
            }
        }

        public bool IsReceptacle { get { return Class == 4; } }

        public string LevelText
        {
            get
            {
                if (!PercentKnown) return "未上报";
                return ((int)Math.Round(Percent)).ToString(CultureInfo.InvariantCulture) + "%";
            }
        }

        public string CapacityText
        {
            get
            {
                if (!Level.HasValue) return "—";
                if (Unit == 19)
                {
                    int v = Level.Value;
                    return ((int)Math.Round((double)Math.Max(0, Math.Min(100, v)))).ToString(CultureInfo.InvariantCulture) + "%";
                }
                string unitText = Unit == 8 ? "张" : (Unit == 7 ? "页" : string.Empty);
                if (MaxCapacity.HasValue)
                    return Level.Value.ToString(CultureInfo.InvariantCulture) + " / " + MaxCapacity.Value.ToString(CultureInfo.InvariantCulture) + unitText;
                return Level.Value.ToString(CultureInfo.InvariantCulture) + unitText;
            }
        }
    }

    internal sealed class TrayStatus
    {
        public string Index = string.Empty;
        public int Type;
        public int CapacityUnit;
        public int Status;
        public string Name = string.Empty;
        public string Description = string.Empty;
        public string MediaName = string.Empty;
        public string TypeText = string.Empty;
        public int? Level;
        public int? MaxCapacity;
        public bool PercentKnown;
        public double Percent;

        public void Compute()
        {
            Percent = 0;
            PercentKnown = false;
            if (!Level.HasValue || Level.Value < 0) return;
            if (CapacityUnit == 19)
            {
                Percent = Math.Max(0, Math.Min(100, Level.Value));
                PercentKnown = true;
            }
            else if (MaxCapacity.HasValue && MaxCapacity.Value > 0)
            {
                Percent = Math.Max(0, Math.Min(100, 100.0 * Level.Value / MaxCapacity.Value));
                PercentKnown = true;
            }
        }

        public bool IsEmpty
        {
            get { return PercentKnown && Percent <= 0.5; }
        }

        public string LevelText
        {
            get
            {
                if (!Level.HasValue) return "未知";
                if (PercentKnown)
                {
                    string unitText = CapacityUnit == 8 ? "张" : string.Empty;
                    string s = ((int)Math.Round(Percent)).ToString(CultureInfo.InvariantCulture) + "%";
                    if (MaxCapacity.HasValue) s += "（" + Level.Value + "/" + MaxCapacity.Value + unitText + "）";
                    return s;
                }
                return Level.Value.ToString(CultureInfo.InvariantCulture);
            }
        }

        public string MediaText
        {
            get
            {
                if (string.IsNullOrEmpty(MediaName)) return "—";
                string m = MediaName;
                if (m.StartsWith("iso-", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = m.Substring(4);
                    if (rest.StartsWith("a4", StringComparison.OrdinalIgnoreCase)) return "A4";
                    if (rest.StartsWith("a3", StringComparison.OrdinalIgnoreCase)) return "A3";
                    if (rest.StartsWith("a5", StringComparison.OrdinalIgnoreCase)) return "A5";
                    if (rest.StartsWith("b5", StringComparison.OrdinalIgnoreCase)) return "B5";
                    if (rest.StartsWith("b4", StringComparison.OrdinalIgnoreCase)) return "B4";
                    if (rest.StartsWith("letter", StringComparison.OrdinalIgnoreCase)) return "Letter";
                    if (rest.StartsWith("legal", StringComparison.OrdinalIgnoreCase)) return "Legal";
                }
                if (m.StartsWith("roc-", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = m.Substring(4);
                    if (rest.StartsWith("16k", StringComparison.OrdinalIgnoreCase)) return "16K";
                }
                if (m.StartsWith("jis-", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = m.Substring(4);
                    if (rest.StartsWith("b5", StringComparison.OrdinalIgnoreCase)) return "JIS B5";
                    if (rest.StartsWith("b4", StringComparison.OrdinalIgnoreCase)) return "JIS B4";
                }
                if (m == "unknown" || m == "na-letter-white") return m == "unknown" ? "未知" : "Letter";
                return m;
            }
        }
    }

    internal sealed class AlertStatus
    {
        public string Index = string.Empty;
        public int Severity;
        public int Training;
        public int Group;
        public int GroupIndex;
        public int Location;
        public int Code;
        public int TimeTicks;
        public string Description = string.Empty;
        public string SeverityText = string.Empty;
        public string GroupText = string.Empty;
        public string CodeText = string.Empty;

        public bool IsCritical { get { return Severity == 3; } }
        public bool IsWarning { get { return Severity == 4 || Severity == 5; } }

        public string CodeWithNumber
        {
            get { return CodeText + "(" + Code + ")"; }
        }
    }

    internal sealed class SnmpStatus
    {
        public bool Responded;
        public string Error = string.Empty;
        public string Ip = string.Empty;
        public string Community = string.Empty;
        public DateTime CollectedAt;
        public string Model = string.Empty;
        public string SysName = string.Empty;
        public string Location = string.Empty;
        public double UpTimeSec;
        public int? HrDeviceStatus;
        public int? HrPrinterStatus;
        public long PageCount;
        public int? CounterUnit;
        public List<SupplyStatus> Supplies = new List<SupplyStatus>();
        public List<TrayStatus> Trays = new List<TrayStatus>();
        public List<OutputTrayStatus> OutputTrays = new List<OutputTrayStatus>();
        public List<AlertStatus> Alerts = new List<AlertStatus>();
        public DeviceWebStatus Web;
        public int CriticalAlerts;
        public int WarningAlerts;
        public int PollDurationMs;

        public SupplyStatus FindSupplyByKeyword(string keyword)
        {
            for (int i = 0; i < Supplies.Count; i++)
            {
                if (Supplies[i].Description.ToLowerInvariant().IndexOf(keyword, StringComparison.Ordinal) >= 0) return Supplies[i];
            }
            return null;
        }

        public List<SupplyStatus> Toners()
        {
            List<SupplyStatus> list = new List<SupplyStatus>();
            for (int i = 0; i < Supplies.Count; i++)
            {
                if (Supplies[i].Type == 3 || Supplies[i].Type == 4) list.Add(Supplies[i]);
            }
            return list;
        }

        public string UpTimeText
        {
            get
            {
                if (UpTimeSec <= 0) return "—";
                TimeSpan t = TimeSpan.FromSeconds(UpTimeSec);
                if (t.TotalDays >= 1) return ((int)t.TotalDays) + " 天 " + t.Hours + " 小时";
                if (t.TotalHours >= 1) return ((int)t.TotalHours) + " 小时 " + t.Minutes + " 分钟";
                return Math.Max(1, (int)t.TotalMinutes) + " 分钟";
            }
        }

        public string CounterUnitText
        {
            get
            {
                if (!CounterUnit.HasValue) return "页";
                switch (CounterUnit.Value)
                {
                    case 7: return "页";
                    case 8: return "张";
                    case 5: return "字符";
                    default: return "页";
                }
            }
        }

        public string OverallText
        {
            get
            {
                if (!Responded) return "SNMP 未响应";
                if (CriticalAlerts > 0 && WarningAlerts > 0) return "严重 " + CriticalAlerts + " · 警告 " + WarningAlerts;
                if (CriticalAlerts > 0) return "严重 " + CriticalAlerts + " 条";
                if (WarningAlerts > 0) return "警告 " + WarningAlerts + " 条";
                return "正常";
            }
        }
    }

    internal sealed class JobInfo
    {
        public int JobId;
        public string Document = string.Empty;
        public string User = string.Empty;
        public string StatusText = string.Empty;
        public uint StatusFlags;
        public int TotalPages;
        public int PagesPrinted;
        public int Position;
        public DateTime Submitted = DateTime.MinValue;
    }

    internal sealed class PrinterStatus
    {
        public string Name = string.Empty;
        public string Driver = string.Empty;
        public string Port = string.Empty;
        public string ServerName = string.Empty;
        public string Comment = string.Empty;
        public string Location = string.Empty;
        public uint Attributes;
        public uint StatusFlags;
        public string StatusText = string.Empty;
        public List<string> StatusConditions = new List<string>();
        public int JobCount;
        public bool IsDefault;
        public bool IsNetwork;
        public bool IsShared;
        public bool IsOffline;
        public bool IsVirtual;
        public string IpAddress = string.Empty;
        public string IpSource = string.Empty;
        public SnmpStatus Snmp;
        public List<JobInfo> Jobs = new List<JobInfo>();
        public DateTime LastUpdate = DateTime.MinValue;
        public string Error = string.Empty;
        public PrinterState State = PrinterState.Unknown;
        public string Headline = "未知";
        public string Subline = string.Empty;
        public bool DevicePrinting;
        public bool SpoolerPrinting;
        public bool NetworkPrinting;
        public int NetworkPrintRate;
        public string DevicePrintState = string.Empty;
        public int PrintPagesDelta;
        public DateTime LastPrintActivity = DateTime.MinValue;

        public void Compute()
        {
            StatusConditions = WinPrinterStatus.Describe(StatusFlags);
            StatusText = WinPrinterStatus.Summary(StatusFlags);
            IsDefault = (Attributes & 0x4) != 0;
            IsNetwork = (Attributes & 0x10) != 0 || !string.IsNullOrEmpty(ServerName);
            IsShared = (Attributes & 0x8) != 0;
            IsOffline = (Attributes & 0x400) != 0 || (StatusFlags & 0x80) != 0 || (StatusFlags & 0x800000) != 0;
            for (int i = 0; i < Jobs.Count; i++) Jobs[i].StatusText = WinPrinterStatus.DescribeJob(Jobs[i].StatusFlags);
            ComputeState();
        }

        private void ComputeState()
        {
            if (IsVirtual)
            {
                State = PrinterState.Virtual;
                Headline = "虚拟打印机";
                Subline = "不产生物理状态";
                return;
            }

            bool snmpOk = Snmp != null && Snmp.Responded;
            AlertStatus firstCritical = null;
            AlertStatus firstWarning = null;
            if (snmpOk)
            {
                for (int i = 0; i < Snmp.Alerts.Count; i++)
                {
                    AlertStatus a = Snmp.Alerts[i];
                    if (a.IsCritical)
                    {
                        if (firstCritical == null) firstCritical = a;
                    }
                    else if (a.IsWarning)
                    {
                        if (firstWarning == null) firstWarning = a;
                    }
                }
            }

            if (IsOffline)
            {
                State = PrinterState.Offline;
                Headline = "脱机";
                Subline = "Windows 标记为脱机";
                return;
            }

            uint errorMask = 0x2u | 0x8u | 0x10u | 0x40000u | 0x400000u | 0x100000u | 0x200000u | 0x800u;
            if ((StatusFlags & errorMask) != 0)
            {
                State = PrinterState.Error;
                Headline = "需要处理";
                Subline = WinPrinterStatus.Summary(StatusFlags);
                return;
            }

            if (HasFullOutputTray)
            {
                State = PrinterState.Warning;
                Headline = "中央托盘已满";
                Subline = "请清空输出托盘后继续打印";
                return;
            }

            uint printMask = 0x400u | 0x100u | 0x200u | 0x4000u;
            bool printingFlags = (StatusFlags & printMask) != 0;
            if (JobCount > 0 || printingFlags || DevicePrinting || SpoolerPrinting || NetworkPrinting)
            {
                State = PrinterState.Printing;
                string deviceState = DevicePrintState;
                if (!string.IsNullOrEmpty(deviceState) && deviceState.IndexOf("复印", StringComparison.Ordinal) >= 0)
                    Headline = "正在复印";
                else if (!string.IsNullOrEmpty(deviceState) && deviceState.IndexOf("扫描", StringComparison.Ordinal) >= 0)
                    Headline = "正在扫描";
                else if (!string.IsNullOrEmpty(deviceState) && DevicePrinting
                    && deviceState.IndexOf("打印", StringComparison.Ordinal) < 0
                    && deviceState.IndexOf("印刷", StringComparison.Ordinal) < 0)
                    Headline = "正在处理";
                else
                    Headline = "正在打印";

                if (JobCount > 0) Subline = "队列中 " + JobCount + " 个任务";
                else if (!string.IsNullOrEmpty(deviceState) && DevicePrinting) Subline = "设备状态：" + deviceState;
                else if (DevicePrinting)
                {
                    if (PrintPagesDelta > 0) Subline = "设备印量 +" + PrintPagesDelta + " 页（可能来自复印或其他电脑）";
                    else Subline = "设备侧检测到打印活动";
                }
                else if (NetworkPrinting) Subline = "正在接收打印数据（网口 " + (NetworkPrintRate > 0 ? ((int)Math.Round(NetworkPrintRate / 1024.0)).ToString(CultureInfo.InvariantCulture) + " KB/s" : "流量") + "）";
                else if (SpoolerPrinting) Subline = "打印任务已提交，打印机处理中";
                else Subline = WinPrinterStatus.Summary(StatusFlags);
                return;
            }

            if (snmpOk && firstCritical != null)
            {
                State = PrinterState.Warning;
                Headline = "需要处理";
                Subline = AlertChinese.Text(firstCritical);
                return;
            }

            if ((StatusFlags & 0x20000u) != 0)
            {
                State = PrinterState.Warning;
                Headline = "墨粉不足";
                Subline = "Windows 报告粉量低";
                return;
            }

            if (snmpOk && firstWarning != null)
            {
                State = PrinterState.Warning;
                Headline = "提示";
                Subline = AlertChinese.Text(firstWarning);
                return;
            }

            if ((StatusFlags & 0x1000000u) != 0)
            {
                State = PrinterState.Ready;
                Headline = "节能待机";
                Subline = "打印机处于省电模式";
                return;
            }

            State = PrinterState.Ready;
            Headline = "就绪";
            Subline = snmpOk ? "SNMP 状态正常" : StatusText;
            DeviceWebStatus deviceWeb = Web;
            if (deviceWeb != null && deviceWeb.Responded && !deviceWeb.StateLooksNormal
                && !string.IsNullOrEmpty(deviceWeb.CurrentState))
            {
                Subline = "设备状态：" + deviceWeb.CurrentState;
            }
        }

        public string StateText
        {
            get
            {
                switch (State)
                {
                    case PrinterState.Ready: return "就绪";
                    case PrinterState.Printing: return "打印中";
                    case PrinterState.Warning: return "告警";
                    case PrinterState.Error: return "错误";
                    case PrinterState.Offline: return "脱机";
                    case PrinterState.Virtual: return "虚拟";
                    default: return "未知";
                }
            }
        }

        public bool NeedsAttention
        {
            get
            {
                return State == PrinterState.Error || State == PrinterState.Offline
                    || (State == PrinterState.Warning && ((Snmp != null && Snmp.CriticalAlerts > 0) || HasFullOutputTray));
            }
        }

        public DeviceWebStatus Web
        {
            get { return Snmp != null ? Snmp.Web : null; }
        }

        /// <summary>Output trays from the device web page when available, otherwise from SNMP.</summary>
        public List<OutputTrayStatus> OutputTrayList()
        {
            DeviceWebStatus web = Web;
            if (web != null && web.Responded && web.OutputTrays.Count > 0) return web.OutputTrays;
            if (Snmp != null && Snmp.OutputTrays.Count > 0) return Snmp.OutputTrays;
            return new List<OutputTrayStatus>();
        }

        public bool HasFullOutputTray
        {
            get
            {
                // SNMP alert 903 = outputMediaTrayFull
                if (Snmp != null)
                {
                    for (int i = 0; i < Snmp.Alerts.Count; i++)
                    {
                        if (Snmp.Alerts[i].Code == 903) return true;
                    }
                    for (int i = 0; i < Snmp.OutputTrays.Count; i++)
                    {
                        if (Snmp.OutputTrays[i].IsFull) return true;
                    }
                }
                DeviceWebStatus web = Web;
                if (web != null && web.Responded)
                {
                    for (int i = 0; i < web.OutputTrays.Count; i++)
                    {
                        if (web.OutputTrays[i].IsFull) return true;
                    }
                }
                return false;
            }
        }
    }

    internal static class AlertChinese
    {
        private static readonly Dictionary<int, string> Map = MakeMap();

        private static Dictionary<int, string> MakeMap()
        {
            Dictionary<int, string> d = new Dictionary<int, string>();
            d[3] = "机盖打开";
            d[4] = "机盖关闭";
            d[5] = "联锁打开";
            d[6] = "联锁关闭";
            d[8] = "卡纸";
            d[9] = "部件缺失";
            d[10] = "部件寿命将尽";
            d[11] = "部件寿命已尽";
            d[12] = "部件几乎耗尽";
            d[13] = "部件已耗尽";
            d[14] = "部件几乎装满";
            d[15] = "部件已装满";
            d[16] = "部件接近上限";
            d[17] = "部件达到上限";
            d[18] = "部件已打开";
            d[19] = "部件已关闭";
            d[20] = "部件已开启";
            d[21] = "部件已关闭电源";
            d[22] = "部件脱机";
            d[23] = "部件节能";
            d[24] = "部件预热中";
            d[26] = "部件被移除";
            d[27] = "资源已添加";
            d[28] = "资源被移除";
            d[29] = "可恢复故障";
            d[30] = "不可恢复故障";
            d[34] = "内存耗尽";
            d[36] = "部件过热";
            d[37] = "定时故障";
            d[38] = "热敏电阻故障";
            d[501] = "前门打开";
            d[502] = "门已关闭";
            d[503] = "已开机";
            d[504] = "已关机";
            d[505] = "NMS 重置";
            d[506] = "手动重置";
            d[507] = "准备打印";
            d[801] = "纸盒缺失";
            d[802] = "纸张尺寸变化";
            d[803] = "纸张克重变化";
            d[804] = "纸张类型变化";
            d[805] = "纸张颜色变化";
            d[807] = "纸张不足";
            d[808] = "纸盒缺纸";
            d[809] = "请求更换纸张";
            d[810] = "需要手动送纸";
            d[811] = "纸盒位置故障";
            d[812] = "纸盒升降故障";
            d[813] = "无法送入所选尺寸";
            d[901] = "出纸盒缺失";
            d[902] = "出纸盒将满";
            d[903] = "出纸盒已满";
            d[904] = "邮箱选纸故障";
            d[1001] = "定影温度过低";
            d[1002] = "定影温度过高";
            d[1003] = "定影定时故障";
            d[1004] = "定影热敏电阻故障";
            d[1005] = "正在调整打印质量";
            d[1101] = "墨粉用尽";
            d[1102] = "墨水用尽";
            d[1103] = "色带用尽";
            d[1104] = "墨粉不足";
            d[1105] = "墨水不足";
            d[1106] = "色带不足";
            d[1107] = "废粉仓将满";
            d[1108] = "废墨仓将满";
            d[1109] = "废粉仓已满";
            d[1110] = "废墨仓已满";
            d[1111] = "感光鼓寿命将尽";
            d[1112] = "感光鼓寿命已尽";
            d[1113] = "显影剂几乎耗尽";
            d[1114] = "显影剂寿命已尽";
            d[1115] = "墨粉盒缺失";
            d[1301] = "纸张通道缺失";
            d[1302] = "纸张通道将满";
            d[1303] = "纸张通道已满";
            d[1304] = "无法双面打印所选纸张";
            d[1501] = "解释器内存增加";
            d[1502] = "解释器内存减少";
            d[1503] = "解释器卡带已添加";
            d[1504] = "解释器卡带已移除";
            d[1505] = "解释器资源已添加";
            d[1506] = "解释器资源已删除";
            d[1507] = "解释器资源不可用";
            d[1509] = "遇到复杂页面";
            d[1801] = "移除二元变化告警";
            return d;
        }

        public static string Text(AlertStatus alert)
        {
            string zh;
            if (Map.TryGetValue(alert.Code, out zh))
            {
                if (!string.IsNullOrEmpty(alert.Description) && alert.Description != alert.CodeText)
                    return zh + "（" + alert.Description + "）";
                return zh;
            }
            if (!string.IsNullOrEmpty(alert.Description)) return alert.Description;
            return alert.CodeText;
        }
    }

    internal static class WinPrinterStatus
    {
        private struct FlagDesc
        {
            public uint Flag;
            public string Text;
            public FlagDesc(uint flag, string text) { Flag = flag; Text = text; }
        }

        private static readonly FlagDesc[] PrinterFlags = new FlagDesc[]
        {
            new FlagDesc(0x1u, "已暂停"),
            new FlagDesc(0x2u, "错误"),
            new FlagDesc(0x4u, "正在删除"),
            new FlagDesc(0x8u, "卡纸"),
            new FlagDesc(0x10u, "缺纸"),
            new FlagDesc(0x20u, "手动送纸"),
            new FlagDesc(0x40u, "纸张问题"),
            new FlagDesc(0x80u, "脱机"),
            new FlagDesc(0x100u, "正在通信"),
            new FlagDesc(0x200u, "忙碌"),
            new FlagDesc(0x400u, "正在打印"),
            new FlagDesc(0x800u, "输出纸盒满"),
            new FlagDesc(0x1000u, "不可用"),
            new FlagDesc(0x2000u, "等待中"),
            new FlagDesc(0x4000u, "处理中"),
            new FlagDesc(0x8000u, "初始化"),
            new FlagDesc(0x10000u, "预热中"),
            new FlagDesc(0x20000u, "墨粉不足"),
            new FlagDesc(0x40000u, "无墨粉"),
            new FlagDesc(0x80000u, "页面无法打印"),
            new FlagDesc(0x100000u, "需要人工干预"),
            new FlagDesc(0x200000u, "内存不足"),
            new FlagDesc(0x400000u, "机盖打开"),
            new FlagDesc(0x800000u, "服务器未知"),
            new FlagDesc(0x1000000u, "节能")
        };

        private static readonly FlagDesc[] JobFlags = new FlagDesc[]
        {
            new FlagDesc(0x1u, "已暂停"),
            new FlagDesc(0x2u, "错误"),
            new FlagDesc(0x4u, "正在删除"),
            new FlagDesc(0x8u, "正在后台处理"),
            new FlagDesc(0x10u, "正在打印"),
            new FlagDesc(0x20u, "脱机"),
            new FlagDesc(0x40u, "缺纸"),
            new FlagDesc(0x80u, "已打印"),
            new FlagDesc(0x100u, "已删除"),
            new FlagDesc(0x200u, "设备队列阻塞"),
            new FlagDesc(0x400u, "需要人工干预"),
            new FlagDesc(0x800u, "重新开始"),
            new FlagDesc(0x1000u, "完成"),
            new FlagDesc(0x2000u, "重试"),
            new FlagDesc(0x4000u, "阻塞")
        };

        public static List<string> Describe(uint status)
        {
            List<string> list = new List<string>();
            for (int i = 0; i < PrinterFlags.Length; i++)
            {
                if ((status & PrinterFlags[i].Flag) != 0) list.Add(PrinterFlags[i].Text);
            }
            return list;
        }

        public static string Summary(uint status)
        {
            if (status == 0) return "正常";
            uint[] priority = new uint[]
            {
                0x80u, 0x8u, 0x10u, 0x2u, 0x40000u, 0x400000u, 0x100000u, 0x800u, 0x200000u,
                0x1u, 0x1000u, 0x800000u, 0x400u, 0x100u, 0x200u, 0x4000u,
                0x8000u, 0x10000u, 0x20000u, 0x1000000u, 0x2000u, 0x20u, 0x40u
            };
            for (int i = 0; i < priority.Length; i++)
            {
                for (int j = 0; j < PrinterFlags.Length; j++)
                {
                    if (PrinterFlags[j].Flag == priority[i] && (status & priority[i]) != 0)
                        return PrinterFlags[j].Text;
                }
            }
            return "正常";
        }

        public static string DescribeJob(uint status)
        {
            if (status == 0) return "排队中";
            for (int i = 0; i < JobFlags.Length; i++)
            {
                if ((status & JobFlags[i].Flag) != 0) return JobFlags[i].Text;
            }
            return "未知";
        }
    }

    internal static class VirtualPrinter
    {
        public static bool IsVirtual(string driver, string port)
        {
            string d = (driver ?? string.Empty).ToLowerInvariant();
            string p = (port ?? string.Empty).ToLowerInvariant();
            if (p.StartsWith("portprompt", StringComparison.Ordinal)) return true;
            if (p.StartsWith("nul:", StringComparison.Ordinal)) return true;
            if (p.StartsWith("file:", StringComparison.Ordinal)) return true;
            if (p.IndexOf("kingsoft", StringComparison.Ordinal) >= 0) return true;
            if (p.IndexOf("pdffactory", StringComparison.Ordinal) >= 0) return true;
            if (p.IndexOf("wps pdf", StringComparison.Ordinal) >= 0) return true;
            string[] keys = new string[] { "print to pdf", "microsoft xps", "onenote", "wps pdf", "pdffactory", "adobe pdf", "foxit", "cutepdf", "virtual" };
            for (int i = 0; i < keys.Length; i++)
            {
                if (d.IndexOf(keys[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }
    }

    internal static class MibText
    {
        public static string SupplyType(int type)
        {
            switch (type)
            {
                case 1: return "其他";
                case 2: return "未知";
                case 3: return "墨粉";
                case 4: return "废粉仓";
                case 5: return "墨水";
                case 6: return "墨盒";
                case 7: return "色带";
                case 8: return "废墨";
                case 9: return "感光鼓";
                case 10: return "显影剂";
                case 11: return "定影油";
                case 12: return "固体蜡";
                case 13: return "色带蜡";
                case 14: return "废蜡";
                case 15: return "定影器";
                case 16: return "电晕丝";
                case 17: return "定影油芯";
                case 18: return "清洁单元";
                case 19: return "定影清洁垫";
                case 20: return "转印单元";
                case 21: return "墨粉盒";
                case 22: return "定影加油器";
                default: return MibEnums.Get(MibEnums.MarkerSuppliesType, type);
            }
        }

        public static string InputType(int type)
        {
            switch (type)
            {
                case 1: return "其他";
                case 2: return "未知";
                case 3: return "可拆卸纸盒";
                case 4: return "固定纸盒";
                case 5: return "手动进纸";
                case 6: return "卷纸";
                case 7: return "折叠纸";
                default: return MibEnums.Get(MibEnums.InputType, type);
            }
        }

        public static string AlertGroup(int group)
        {
            switch (group)
            {
                case 1: return "其他";
                case 3: return "存储";
                case 4: return "设备";
                case 5: return "打印机";
                case 6: return "机盖";
                case 7: return "本地化";
                case 8: return "进纸";
                case 9: return "出纸";
                case 10: return "打印引擎";
                case 11: return "耗材";
                case 12: return "彩色耗材";
                case 13: return "纸张通道";
                case 14: return "通道";
                case 15: return "解释器";
                case 16: return "显示屏";
                case 17: return "指示灯";
                case 18: return "告警";
                default: return MibEnums.Get(MibEnums.AlertGroup, group);
            }
        }

        public static string AlertSeverity(int severity)
        {
            switch (severity)
            {
                case 1: return "其他";
                case 3: return "严重";
                case 4: return "警告";
                case 5: return "提示";
                default: return MibEnums.Get(MibEnums.AlertSeverityLevel, severity);
            }
        }

        public static string AuxStatus(int status)
        {
            switch (status)
            {
                case 1: return "其他";
                case 2: return "未知";
                case 3: return "正常";
                case 4: return "关闭";
                default: return "未知";
            }
        }
    }

    internal sealed class AppConfig
    {
        public bool SnmpEnabled = true;
        public string Community = "public";
        public int SnmpIntervalMs = 3000;
        public int SnmpTimeoutMs = 800;
        public int SnmpRetries = 2;
        public bool WebStatusEnabled = true;
        public bool TrafficDetectionEnabled = true;
        public int UiIntervalMs = 1000;
        public bool HideVirtual = false;
        public bool MinimizeToTray = false;
        public bool AutoStart = false;
        public Dictionary<string, string> IpOverrides = new Dictionary<string, string>();

        public static AppConfig Load(string path)
        {
            AppConfig cfg = new AppConfig();
            try
            {
                if (!File.Exists(path)) return cfg;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                string section = string.Empty;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith(";", StringComparison.Ordinal)) continue;
                    if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                    {
                        section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();
                    if (section == "snmp")
                    {
                        if (key == "enabled") cfg.SnmpEnabled = ParseBool(value, cfg.SnmpEnabled);
                        else if (key == "community") cfg.Community = value.Length == 0 ? "public" : value;
                        else if (key == "interval") cfg.SnmpIntervalMs = Clamp(ParseInt(value, 3000), 1000, 60000);
                        else if (key == "timeout") cfg.SnmpTimeoutMs = Clamp(ParseInt(value, 800), 200, 5000);
                        else if (key == "retries") cfg.SnmpRetries = Clamp(ParseInt(value, 2), 0, 5);
                        else if (key == "webstatus") cfg.WebStatusEnabled = ParseBool(value, cfg.WebStatusEnabled);
                        else if (key == "traffic") cfg.TrafficDetectionEnabled = ParseBool(value, cfg.TrafficDetectionEnabled);
                    }
                    else if (section == "ui")
                    {
                        if (key == "interval") cfg.UiIntervalMs = Clamp(ParseInt(value, 1000), 300, 5000);
                        else if (key == "hide_virtual") cfg.HideVirtual = ParseBool(value, cfg.HideVirtual);
                        else if (key == "minimize_to_tray") cfg.MinimizeToTray = ParseBool(value, cfg.MinimizeToTray);
                        else if (key == "autostart") cfg.AutoStart = ParseBool(value, cfg.AutoStart);
                    }
                    else if (section == "ip-override" && key.Length > 0 && value.Length > 0)
                    {
                        cfg.IpOverrides[key] = value;
                    }
                }
            }
            catch (Exception)
            {
                // configuration problems must never stop the monitor
            }
            return cfg;
        }

        public void Save(string path)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# 打印机状态监视器配置");
                sb.AppendLine("[snmp]");
                sb.AppendLine("enabled=" + (SnmpEnabled ? "1" : "0"));
                sb.AppendLine("community=" + Community);
                sb.AppendLine("interval=" + SnmpIntervalMs.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("timeout=" + SnmpTimeoutMs.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("retries=" + SnmpRetries.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("webstatus=" + (WebStatusEnabled ? "1" : "0"));
                sb.AppendLine("traffic=" + (TrafficDetectionEnabled ? "1" : "0"));
                sb.AppendLine();
                sb.AppendLine("[ui]");
                sb.AppendLine("interval=" + UiIntervalMs.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("hide_virtual=" + (HideVirtual ? "1" : "0"));
                sb.AppendLine("minimize_to_tray=" + (MinimizeToTray ? "1" : "0"));
                sb.AppendLine("autostart=" + (AutoStart ? "1" : "0"));
                sb.AppendLine();
                sb.AppendLine("# 手动指定打印机 IP（适用于 WSD 端口或自动识别失败的打印机）");
                sb.AppendLine("[ip-override]");
                List<string> keys = new List<string>(IpOverrides.Keys);
                keys.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < keys.Count; i++) sb.AppendLine(keys[i] + "=" + IpOverrides[keys[i]]);
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception)
            {
            }
        }

        private static int ParseInt(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private static bool ParseBool(string s, bool fallback)
        {
            s = s.Trim().ToLowerInvariant();
            if (s == "1" || s == "true" || s == "yes" || s == "on") return true;
            if (s == "0" || s == "false" || s == "no" || s == "off") return false;
            return fallback;
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
