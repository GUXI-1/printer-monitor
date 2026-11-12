// Reads the embedded web status pages of SHARP MFPs (device_status.html / main.html)
// to obtain information the standard Printer MIB does not expose on this device,
// e.g. the output tray ("中央托盘") state and the device's own status text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PrinterMonitor
{
    internal sealed class OutputTrayStatus
    {
        public string Name = string.Empty;
        public string State = string.Empty;
        public bool IsFull;
        public bool FromWeb;
        public bool PercentKnown;
        public double PercentFull;
        public int? MaxCapacity;
        public int? RemainingCapacity;
        public int Status;
        public string StatusText = string.Empty;

        public string SummaryText
        {
            get
            {
                if (PercentKnown && MaxCapacity.HasValue && RemainingCapacity.HasValue)
                {
                    return "剩余 " + RemainingCapacity.Value + " / " + MaxCapacity.Value + " 张";
                }
                if (!string.IsNullOrEmpty(State)) return State;
                return "未知";
            }
        }
    }

    internal sealed class WebConsumableStatus
    {
        public string Name = string.Empty;
        public string State = string.Empty;
    }

    internal sealed class DeviceWebStatus
    {
        public bool Responded;
        public bool Supported;
        public string Error = string.Empty;
        public string Ip = string.Empty;
        public DateTime CollectedAt;
        public string Model = string.Empty;
        public string MachineNumber = string.Empty;
        public string DeviceName = string.Empty;
        public string Location = string.Empty;
        public string CurrentState = string.Empty;
        public List<OutputTrayStatus> OutputTrays = new List<OutputTrayStatus>();
        public List<WebConsumableStatus> Consumables = new List<WebConsumableStatus>();
        public int FetchMs;

        public bool HasFullOutputTray
        {
            get
            {
                for (int i = 0; i < OutputTrays.Count; i++)
                {
                    if (OutputTrays[i].IsFull) return true;
                }
                return false;
            }
        }

        public string OutputTraySummary
        {
            get
            {
                if (OutputTrays.Count == 0) return string.Empty;
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < OutputTrays.Count; i++)
                {
                    if (i > 0) sb.Append(" · ");
                    sb.Append(OutputTrays[i].Name).Append(' ').Append(OutputTrays[i].SummaryText);
                }
                return sb.ToString();
            }
        }

        /// <summary>True when the device reports a normal state (or no state at all).</summary>
        public bool StateLooksNormal
        {
            get
            {
                if (string.IsNullOrEmpty(CurrentState)) return true;
                if (IsNormalWord(CurrentState)) return true;
                string[] badWords = new string[] { "错误", "异常", "卡纸", "维护", "更换", "超过", "故障", "停止", "不能", "未就绪", "缺少", "不足", "已满" };
                for (int i = 0; i < badWords.Length; i++)
                {
                    if (CurrentState.IndexOf(badWords[i], StringComparison.Ordinal) >= 0) return false;
                }
                return true;
            }
        }

        /// <summary>True when the device web page reports an active print/copy job.</summary>
        public bool LooksLikePrinting
        {
            get
            {
                if (string.IsNullOrEmpty(CurrentState)) return false;
                string[] words = new string[] { "打印", "印刷", "复印", "扫描", "发送", "接收", "传真", "处理中", "工作中", "printing", "copying", "scanning" };
                for (int i = 0; i < words.Length; i++)
                {
                    if (CurrentState.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
                return false;
            }
        }

        private static bool IsNormalWord(string state)
        {
            string[] good = new string[] { "正常", "就绪", "待机", "可以打印", "无异常" };
            for (int i = 0; i < good.Length; i++)
            {
                if (state.IndexOf(good[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }
    }

    internal static class SharpWeb
    {
        public static DeviceWebStatus Fetch(string ip, int timeoutMs)
        {
            DeviceWebStatus status = new DeviceWebStatus();
            status.Ip = ip;
            status.CollectedAt = DateTime.Now;
            DateTime started = DateTime.Now;

            string mainHtml = GetPage("http://" + ip + "/main.html", timeoutMs);
            string deviceHtml = GetPage("http://" + ip + "/device_status.html", timeoutMs);
            status.FetchMs = (int)(DateTime.Now - started).TotalMilliseconds;

            if (mainHtml == null && deviceHtml == null)
            {
                status.Responded = false;
                status.Error = "设备网页无响应";
                return status;
            }
            status.Responded = true;
            bool parsed = false;
            try
            {
                if (mainHtml != null) parsed |= ParseMain(status, StripHtml(mainHtml));
                if (deviceHtml != null) parsed |= ParseDeviceStatus(status, StripHtml(deviceHtml));
            }
            catch (Exception ex)
            {
                status.Error = "网页解析失败：" + ex.Message;
            }
            status.Supported = parsed;
            if (!parsed && status.Error.Length == 0) status.Error = "未识别的设备网页格式";
            return status;
        }

        private static string GetPage(string url, int timeoutMs)
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.UserAgent = "PrinterMonitor/1.0";
                request.KeepAlive = false;
                request.Proxy = null;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false)))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string StripHtml(string html)
        {
            string text = Regex.Replace(html, @"<script[\s\S]*?</script>", " ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<style[\s\S]*?</style>", " ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<[^>]+>", " ");
            text = text.Replace("&nbsp;", " ").Replace("&amp;", "&").Replace("&lt;", "<")
                       .Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&#39;", "'");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        private static bool ParseMain(DeviceWebStatus status, string text)
        {
            Match match = Regex.Match(text, @"机器编号[:：]\s*(.*?)\s*名称[:：]\s*(.*?)\s*型号[:：]\s*(.*?)\s*机器位置[:：]\s*(.*?)\s*当前状态[:：]\s*(.*?)\s*备注");
            if (!match.Success) return false;
            status.MachineNumber = match.Groups[1].Value.Trim();
            status.DeviceName = match.Groups[2].Value.Trim();
            status.Model = match.Groups[3].Value.Trim();
            status.Location = match.Groups[4].Value.Trim();
            status.CurrentState = match.Groups[5].Value.Trim();
            return true;
        }

        private static bool ParseDeviceStatus(DeviceWebStatus status, string text)
        {
            bool parsed = false;

            int outIndex = text.LastIndexOf("输出托盘状态", StringComparison.Ordinal);
            if (outIndex >= 0)
            {
                int endIndex = text.IndexOf("消耗品状态", outIndex, StringComparison.Ordinal);
                string section = endIndex > outIndex
                    ? text.Substring(outIndex, endIndex - outIndex)
                    : text.Substring(outIndex);
                section = section.Substring("输出托盘状态".Length).Trim();
                section = Regex.Replace(section, @"^\s*纸盒名称\s+状态\s*", string.Empty);
                string[] parts = section.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i + 1 < parts.Length; i += 2)
                {
                    OutputTrayStatus tray = new OutputTrayStatus();
                    tray.Name = parts[i].Trim();
                    tray.State = parts[i + 1].Trim();
                    tray.FromWeb = true;
                    tray.IsFull = StateIsFull(tray.State);
                    if (tray.Name.Length > 0) status.OutputTrays.Add(tray);
                }
                parsed = true;
            }

            int consumableIndex = text.IndexOf("消耗品信息", StringComparison.Ordinal);
            if (consumableIndex >= 0)
            {
                int endIndex = text.IndexOf("设备配置", consumableIndex, StringComparison.Ordinal);
                string section = endIndex > consumableIndex
                    ? text.Substring(consumableIndex, endIndex - consumableIndex)
                    : text.Substring(consumableIndex);
                section = section.Substring("消耗品信息".Length).Trim();
                section = Regex.Replace(section, @"^\s*状态\s*", string.Empty);
                string[] parts = section.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i + 1 < parts.Length; i += 2)
                {
                    WebConsumableStatus consumable = new WebConsumableStatus();
                    consumable.Name = parts[i].Trim();
                    consumable.State = parts[i + 1].Trim();
                    if (consumable.Name.Length > 0) status.Consumables.Add(consumable);
                }
                parsed = true;
            }

            return parsed;
        }

        public static bool StateIsFull(string state)
        {
            if (string.IsNullOrEmpty(state)) return false;
            if (state.IndexOf("未满", StringComparison.Ordinal) >= 0) return false;
            if (state.IndexOf("已满", StringComparison.Ordinal) >= 0) return true;
            if (state.IndexOf("溢出", StringComparison.Ordinal) >= 0) return true;
            return state.Trim() == "满";
        }
    }
}
