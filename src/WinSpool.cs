// Windows print spooler access (EnumPrinters / EnumJobs) + port address resolution.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PrinterMonitor
{
    internal sealed class SpoolPrinter
    {
        public string Name = string.Empty;
        public string Driver = string.Empty;
        public string Port = string.Empty;
        public string Server = string.Empty;
        public string Share = string.Empty;
        public string Comment = string.Empty;
        public string Location = string.Empty;
        public uint Attributes;
        public uint Status;
        public int JobCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PRINTER_INFO_2
    {
        public IntPtr pServerName;
        public IntPtr pPrinterName;
        public IntPtr pShareName;
        public IntPtr pPortName;
        public IntPtr pDriverName;
        public IntPtr pComment;
        public IntPtr pLocation;
        public IntPtr pDevMode;
        public IntPtr pSepFile;
        public IntPtr pPrintProcessor;
        public IntPtr pDatatype;
        public IntPtr pParameters;
        public IntPtr pSecurityDescriptor;
        public uint Attributes;
        public uint Priority;
        public uint DefaultPriority;
        public uint StartTime;
        public uint UntilTime;
        public uint Status;
        public uint cJobs;
        public uint AveragePPM;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SYSTEMTIME
    {
        public ushort wYear;
        public ushort wMonth;
        public ushort wDayOfWeek;
        public ushort wDay;
        public ushort wHour;
        public ushort wMinute;
        public ushort wSecond;
        public ushort wMilliseconds;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct JOB_INFO_1
    {
        public uint JobId;
        public IntPtr pPrinterName;
        public IntPtr pMachineName;
        public IntPtr pUserName;
        public IntPtr pDocument;
        public IntPtr pDatatype;
        public IntPtr pStatus;
        public uint Status;
        public uint Priority;
        public uint Position;
        public uint TotalPages;
        public uint PagesPrinted;
        public SYSTEMTIME Submitted;
    }

    internal static class WinSpool
    {
        private const int PRINTER_ENUM_LOCAL = 0x2;
        private const int PRINTER_ENUM_CONNECTIONS = 0x4;
        private const int ERROR_INSUFFICIENT_BUFFER = 122;

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "EnumPrintersW")]
        private static extern bool EnumPrinters(int flags, string name, int level, IntPtr buffer, int bufferSize, out int needed, out int returned);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "OpenPrinterW")]
        private static extern bool OpenPrinter(string printerName, out IntPtr handle, IntPtr defaultPrinter);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool ClosePrinter(IntPtr handle);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "EnumJobsW")]
        private static extern bool EnumJobs(IntPtr handle, int firstJob, int numberOfJobs, int level, IntPtr buffer, int bufferSize, out int needed, out int returned);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetDefaultPrinterW")]
        private static extern bool GetDefaultPrinter(StringBuilder buffer, ref int size);

        public static string GetDefaultPrinterName()
        {
            int size = 0;
            GetDefaultPrinter(null, ref size);
            if (size <= 0) return null;
            StringBuilder buffer = new StringBuilder(size);
            if (GetDefaultPrinter(buffer, ref size)) return buffer.ToString();
            return null;
        }

        public static List<SpoolPrinter> GetPrinters(out string error)
        {
            error = string.Empty;
            List<SpoolPrinter> list = new List<SpoolPrinter>();
            string defaultPrinter = GetDefaultPrinterName();
            int needed = 0;
            int returned = 0;
            int flags = PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (!EnumPrinters(flags, null, 2, IntPtr.Zero, 0, out needed, out returned))
                {
                    int code = Marshal.GetLastWin32Error();
                    if (code != ERROR_INSUFFICIENT_BUFFER)
                    {
                        error = Win32Text(code);
                        return list;
                    }
                }
                if (needed <= 0) return list;

                IntPtr buffer = Marshal.AllocHGlobal(needed);
                try
                {
                    if (!EnumPrinters(flags, null, 2, buffer, needed, out needed, out returned))
                    {
                        int code = Marshal.GetLastWin32Error();
                        if (code == ERROR_INSUFFICIENT_BUFFER) continue; // printer list changed, retry
                        error = Win32Text(code);
                        return list;
                    }
                    int size = Marshal.SizeOf(typeof(PRINTER_INFO_2));
                    for (int i = 0; i < returned; i++)
                    {
                        IntPtr ptr = new IntPtr(buffer.ToInt64() + (long)i * size);
                        PRINTER_INFO_2 info = (PRINTER_INFO_2)Marshal.PtrToStructure(ptr, typeof(PRINTER_INFO_2));
                        SpoolPrinter p = new SpoolPrinter();
                        p.Server = PointerText(info.pServerName);
                        p.Name = PointerText(info.pPrinterName);
                        p.Share = PointerText(info.pShareName);
                        p.Port = PointerText(info.pPortName);
                        p.Driver = PointerText(info.pDriverName);
                        p.Comment = PointerText(info.pComment);
                        p.Location = PointerText(info.pLocation);
                        p.Attributes = info.Attributes;
                        p.Status = info.Status;
                        p.JobCount = (int)info.cJobs;
                        if (!string.IsNullOrEmpty(defaultPrinter)
                            && string.Equals(p.Name, defaultPrinter, StringComparison.OrdinalIgnoreCase))
                        {
                            p.Attributes |= 0x4; // PRINTER_ATTRIBUTE_DEFAULT not always reported by EnumPrinters
                        }
                        if (!string.IsNullOrEmpty(p.Name)) list.Add(p);
                    }
                    return list;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            return list;
        }

        public static List<JobInfo> GetJobs(string printerName, int maxJobs, out string error)
        {
            error = string.Empty;
            List<JobInfo> list = new List<JobInfo>();
            IntPtr handle;
            if (!OpenPrinter(printerName, out handle, IntPtr.Zero))
            {
                error = Win32Text(Marshal.GetLastWin32Error());
                return list;
            }
            try
            {
                int needed = 0;
                int returned = 0;
                if (!EnumJobs(handle, 0, maxJobs, 1, IntPtr.Zero, 0, out needed, out returned))
                {
                    int code = Marshal.GetLastWin32Error();
                    if (code != ERROR_INSUFFICIENT_BUFFER)
                    {
                        error = Win32Text(code);
                        return list;
                    }
                }
                if (needed <= 0) return list;
                IntPtr buffer = Marshal.AllocHGlobal(needed);
                try
                {
                    if (!EnumJobs(handle, 0, maxJobs, 1, buffer, needed, out needed, out returned))
                    {
                        error = Win32Text(Marshal.GetLastWin32Error());
                        return list;
                    }
                    int size = Marshal.SizeOf(typeof(JOB_INFO_1));
                    for (int i = 0; i < returned; i++)
                    {
                        IntPtr ptr = new IntPtr(buffer.ToInt64() + (long)i * size);
                        JOB_INFO_1 info = (JOB_INFO_1)Marshal.PtrToStructure(ptr, typeof(JOB_INFO_1));
                        JobInfo job = new JobInfo();
                        job.JobId = (int)info.JobId;
                        job.Document = PointerText(info.pDocument);
                        job.User = PointerText(info.pUserName);
                        job.StatusFlags = info.Status;
                        job.TotalPages = (int)info.TotalPages;
                        job.PagesPrinted = (int)info.PagesPrinted;
                        job.Position = (int)info.Position;
                        if (info.Submitted.wYear >= 1601 && info.Submitted.wYear <= 2200)
                        {
                            try
                            {
                                job.Submitted = new DateTime(info.Submitted.wYear, info.Submitted.wMonth, info.Submitted.wDay,
                                    info.Submitted.wHour, info.Submitted.wMinute, info.Submitted.wSecond);
                            }
                            catch (Exception)
                            {
                                job.Submitted = DateTime.MinValue;
                            }
                        }
                        list.Add(job);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            finally
            {
                ClosePrinter(handle);
            }
            return list;
        }

        /// <summary>Resolve the network address of a printer port. Returns null when unknown.</summary>
        public static string ResolvePrinterIp(string printerName, string portName, Dictionary<string, string> overrides, out string source)
        {
            source = string.Empty;
            if (string.IsNullOrEmpty(portName)) return null;

            if (overrides != null)
            {
                string value;
                if (overrides.TryGetValue(printerName, out value) && IsIpv4(value))
                {
                    source = "手动配置";
                    return value;
                }
                if (overrides.TryGetValue(portName, out value) && IsIpv4(value))
                {
                    source = "手动配置（端口）";
                    return value;
                }
            }

            try
            {
                string subKey = @"SYSTEM\CurrentControlSet\Control\Print\Monitors\Standard TCP/IP Port\Ports\" + portName;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(subKey))
                {
                    if (key != null)
                    {
                        string address = key.GetValue("IPAddress") as string;
                        if (IsIpv4(address))
                        {
                            source = "TCP/IP 端口";
                            return address;
                        }
                        string host = key.GetValue("HostName") as string;
                        if (!string.IsNullOrEmpty(host))
                        {
                            string resolved = ResolveHost(host);
                            if (resolved != null)
                            {
                                source = "主机名解析";
                                return resolved;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            string fromName = FindIp(portName);
            if (fromName != null)
            {
                source = "端口名称";
                return fromName;
            }

            return null;
        }

        private static string ResolveHost(string host)
        {
            try
            {
                IPHostEntry entry = Dns.GetHostEntry(host);
                for (int i = 0; i < entry.AddressList.Length; i++)
                {
                    IPAddress address = entry.AddressList[i];
                    if (address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        string s = address.ToString();
                        if (IsIpv4(s)) return s;
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private static readonly Regex Ipv4Pattern = new Regex(@"(?<!\d)(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?!\d)", RegexOptions.Compiled);

        private static string FindIp(string text)
        {
            Match match = Ipv4Pattern.Match(text ?? string.Empty);
            if (!match.Success) return null;
            int a, b, c, d;
            if (!int.TryParse(match.Groups[1].Value, out a)) return null;
            if (!int.TryParse(match.Groups[2].Value, out b)) return null;
            if (!int.TryParse(match.Groups[3].Value, out c)) return null;
            if (!int.TryParse(match.Groups[4].Value, out d)) return null;
            if (a > 255 || b > 255 || c > 255 || d > 255) return null;
            return match.Value;
        }

        public static bool IsIpv4(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string value = text.Trim();
            return FindIp(value) == value && value.Split('.').Length == 4;
        }

        private static string PointerText(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return string.Empty;
            try
            {
                return Marshal.PtrToStringUni(ptr) ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string Win32Text(int code)
        {
            try
            {
                return new Win32Exception(code).Message + "（" + code + "）";
            }
            catch (Exception)
            {
                return "错误代码 " + code;
            }
        }
    }
}
