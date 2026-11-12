// Background polling service: spooler status every cycle, SNMP status at a lower rate.
using System;
using System.Collections.Generic;
using System.Threading;

namespace PrinterMonitor
{
    internal sealed class MonitorSnapshot
    {
        public List<PrinterStatus> Printers = new List<PrinterStatus>();
        public DateTime Updated;
        public string SelectedPrinter = string.Empty;
        public string Error = string.Empty;
        public int Version;
    }

    internal sealed class MonitorService : IDisposable
    {
        private sealed class IpCacheEntry
        {
            public string Ip;
            public string Source;
            public DateTime NextTry;
        }

        private readonly object sync = new object();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Dictionary<string, IpCacheEntry> ipCache = new Dictionary<string, IpCacheEntry>();
        private readonly Dictionary<string, DateTime> nextSnmp = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, SnmpStatus> snmpCache = new Dictionary<string, SnmpStatus>();
        private readonly Dictionary<string, long> lastPageCounts = new Dictionary<string, long>();
        private readonly Dictionary<string, DateTime> printActivityUntil = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, int> lastPrintDelta = new Dictionary<string, int>();
        private readonly Dictionary<string, DateTime> lastPrintAt = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, int> quickProbeFailures = new Dictionary<string, int>();
        private readonly Dictionary<string, DateTime> quickProbeDisabledUntil = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> spoolerActivityUntil = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> lastLocalPrintAt = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, int> trafficIfIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, DateTime> trafficIfRetry = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, long> lastTrafficOctets = new Dictionary<string, long>();
        private readonly Dictionary<string, long> lastTrafficUcast = new Dictionary<string, long>();
        private readonly Dictionary<string, DateTime> lastTrafficAt = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> networkActivityUntil = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> lastNetworkPrintAt = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, double> lastNetworkRate = new Dictionary<string, double>();
        private Thread worker;
        private volatile bool stopping;
        private volatile bool forceRefresh;
        private volatile string selectedPrinter = string.Empty;
        private MonitorSnapshot latest = new MonitorSnapshot();
        private int version;

        public readonly AppConfig Config;
        public readonly string ConfigPath;
        public string LastError = string.Empty;

        public MonitorService(AppConfig config, string configPath)
        {
            Config = config;
            ConfigPath = configPath;
        }

        public string SelectedPrinter
        {
            get { return selectedPrinter; }
            set { selectedPrinter = value ?? string.Empty; }
        }

        public MonitorSnapshot Latest
        {
            get { lock (sync) { return latest; } }
        }

        public void Start()
        {
            if (worker != null) return;
            stopping = false;
            worker = new Thread(WorkerLoop);
            worker.IsBackground = true;
            worker.Name = "PrinterStatusPoller";
            worker.Start();
        }

        public void Stop()
        {
            stopping = true;
            forceRefresh = false;
            nextSnmp.Clear();
            wake.Set();
            Thread thread = worker;
            worker = null;
            if (thread != null) thread.Join(2000);
        }

        public void RefreshNow()
        {
            forceRefresh = true;
            wake.Set();
        }

        private void WorkerLoop()
        {
            while (!stopping)
            {
                try
                {
                    // falls through to the wait below
                    MonitorSnapshot snapshot = Collect();
                    lock (sync)
                    {
                        version++;
                        snapshot.Version = version;
                        latest = snapshot;
                    }
                }
                catch (Exception ex)
                {
                    lock (sync)
                    {
                        MonitorSnapshot snapshot = latest;
                        snapshot.Error = "监控异常：" + ex.Message;
                    }
                }
                int wait = Math.Max(200, Config.UiIntervalMs);
                wake.WaitOne(wait);
            }
        }

        private MonitorSnapshot Collect()
        {
            if (forceRefresh)
            {
                forceRefresh = false;
                lock (snmpCache) { nextSnmp.Clear(); }
            }

            MonitorSnapshot snapshot = new MonitorSnapshot();
            snapshot.Updated = DateTime.Now;
            snapshot.SelectedPrinter = SelectedPrinter;

            string enumError;
            List<SpoolPrinter> spoolPrinters = WinSpool.GetPrinters(out enumError);
            snapshot.Error = enumError;

            for (int i = 0; i < spoolPrinters.Count; i++)
            {
                SpoolPrinter sp = spoolPrinters[i];
                PrinterStatus status = new PrinterStatus();
                status.Name = sp.Name;
                status.Driver = sp.Driver;
                status.Port = sp.Port;
                status.ServerName = sp.Server;
                status.Comment = sp.Comment;
                status.Location = sp.Location;
                status.Attributes = sp.Attributes;
                status.StatusFlags = sp.Status;
                status.JobCount = sp.JobCount;
                status.LastUpdate = snapshot.Updated;
                status.IsVirtual = VirtualPrinter.IsVirtual(sp.Driver, sp.Port);

                if (!status.IsVirtual)
                {
                    string ip;
                    string source;
                    ResolveIpCached(sp, out ip, out source);
                    status.IpAddress = ip;
                    status.IpSource = source;

                    if (!string.IsNullOrEmpty(ip) && Config.SnmpEnabled)
                    {
                        status.Snmp = GetSnmpStatus(sp, ip, snapshot.Updated);
                        ApplyPrintDetection(status, sp, ip, snapshot.Updated);
                        QuickPrintProbe(status, sp, ip, snapshot.Updated);
                    }
                }

                bool localJobActivity = sp.JobCount > 0;
                if (SelectedPrinter == sp.Name || sp.JobCount > 0)
                {
                    string jobsError;
                    status.Jobs = WinSpool.GetJobs(sp.Name, 60, out jobsError);
                    if (!string.IsNullOrEmpty(jobsError) && SelectedPrinter == sp.Name) status.Error = jobsError;
                    if (status.Jobs.Count > 0)
                    {
                        localJobActivity = true;
                        if (sp.JobCount > 0) status.JobCount = Math.Max(status.JobCount, status.Jobs.Count);
                    }
                }
                string activityKey = sp.Name + "|" + status.IpAddress;
                if (localJobActivity)
                {
                    spoolerActivityUntil[activityKey] = snapshot.Updated.AddSeconds(15);
                    lastLocalPrintAt[activityKey] = snapshot.Updated;
                }
                DateTime spoolerUntil;
                if (spoolerActivityUntil.TryGetValue(activityKey, out spoolerUntil) && snapshot.Updated < spoolerUntil)
                {
                    status.SpoolerPrinting = true;
                }

                PrepareSnmp(status.Snmp);
                status.Compute();
                snapshot.Printers.Add(status);
            }

            SortPrinters(snapshot.Printers);
            return snapshot;
        }

        private static void PrepareSnmp(SnmpStatus snmp)
        {
            if (snmp == null) return;
            for (int i = 0; i < snmp.Supplies.Count; i++) snmp.Supplies[i].Compute();
            for (int i = 0; i < snmp.Trays.Count; i++) snmp.Trays[i].Compute();
        }

        private void ResolveIpCached(SpoolPrinter sp, out string ip, out string source)
        {
            ip = null;
            source = string.Empty;
            string key = sp.Port;
            if (string.IsNullOrEmpty(key))
            {
                key = "name:" + sp.Name;
                string value;
                if (Config.IpOverrides.TryGetValue(sp.Name, out value) && WinSpool.IsIpv4(value))
                {
                    ip = value;
                    source = "手动配置";
                }
                return;
            }

            IpCacheEntry entry;
            DateTime now = DateTime.Now;
            ipCache.TryGetValue(key, out entry);
            if (entry != null && entry.Ip != null)
            {
                ip = entry.Ip;
                source = entry.Source;
                return;
            }
            if (entry != null && now < entry.NextTry)
            {
                source = entry.Source;
                return;
            }

            string resolvedSource;
            string resolved = WinSpool.ResolvePrinterIp(sp.Name, sp.Port, Config.IpOverrides, out resolvedSource);
            if (entry == null)
            {
                entry = new IpCacheEntry();
                ipCache[key] = entry;
            }
            entry.Ip = resolved;
            entry.Source = resolvedSource;
            entry.NextTry = resolved == null ? now.AddSeconds(60) : DateTime.MaxValue;
            ip = resolved;
            source = resolvedSource;
        }

        private SnmpStatus GetSnmpStatus(SpoolPrinter sp, string ip, DateTime now)
        {
            string key = sp.Name + "|" + ip;
            lock (snmpCache)
            {
                DateTime due;
                if (!nextSnmp.TryGetValue(key, out due) || now >= due)
                {
                    try
                    {
                        DateTime started = DateTime.Now;
                        SnmpStatus status = SnmpCollector.Collect(ip, Config);
                        status.PollDurationMs = (int)(DateTime.Now - started).TotalMilliseconds;
                        snmpCache[key] = status;
                        nextSnmp[key] = now.AddMilliseconds(Math.Max(1000, Config.SnmpIntervalMs));
                        LastError = string.Empty;
                        return status;
                    }
                    catch (Exception ex)
                    {
                        SnmpStatus failed = new SnmpStatus();
                        failed.Ip = ip;
                        failed.Community = Config.Community;
                        failed.Responded = false;
                        failed.Error = ex.Message;
                        failed.CollectedAt = now;
                        snmpCache[key] = failed;
                        int backoff = Math.Max(5000, Config.SnmpIntervalMs);
                        nextSnmp[key] = now.AddMilliseconds(backoff);
                        LastError = sp.Name + "：" + ex.Message;
                        return failed;
                    }
                }
                SnmpStatus cached;
                if (snmpCache.TryGetValue(key, out cached)) return cached;
                return null;
            }
        }

        /// <summary>
        /// Detect device-side printing activity: the printer's life page counter increases while
        /// pages are printed/copied (also catches jobs from other computers or copy operations which
        /// never appear in the local Windows spooler).
        /// </summary>
        private void ApplyPrintDetection(PrinterStatus status, SpoolPrinter sp, string ip, DateTime now)
        {
            SnmpStatus snmp = status.Snmp;
            if (snmp == null || !snmp.Responded) return;
            string key = sp.Name + "|" + ip;

            RegisterPageCount(key, snmp.PageCount, now, status);

            DateTime until;
            bool active = printActivityUntil.TryGetValue(key, out until) && now < until;
            if (active)
            {
                status.DevicePrinting = true;
                int delta;
                if (lastPrintDelta.TryGetValue(key, out delta)) status.PrintPagesDelta = delta;
                DateTime lastAt;
                if (lastPrintAt.TryGetValue(key, out lastAt)) status.LastPrintActivity = lastAt;
            }

            DeviceWebStatus web = snmp.Web;
            if (web != null && web.Responded && web.LooksLikePrinting)
            {
                status.DevicePrinting = true;
                status.DevicePrintState = web.CurrentState;
            }
        }

        /// <summary>Fast (1 s) probe: page counter + printer inbound network traffic (print data from any PC).</summary>
        private void QuickPrintProbe(PrinterStatus status, SpoolPrinter sp, string ip, DateTime now)
        {
            if (status.Snmp == null || !status.Snmp.Responded) return;
            string key = sp.Name + "|" + ip;
            DateTime disabledUntil;
            if (quickProbeDisabledUntil.TryGetValue(key, out disabledUntil) && now < disabledUntil) return;

            int ifIndex = 0;
            bool trafficWanted = Config.TrafficDetectionEnabled;
            if (trafficWanted)
            {
                if (!trafficIfIndex.TryGetValue(key, out ifIndex))
                {
                    DateTime retry;
                    if (!trafficIfRetry.TryGetValue(key, out retry) || now >= retry)
                    {
                        ifIndex = TrafficProbe.DiscoverInterface(ip, Config.Community, 600);
                        if (ifIndex > 0) trafficIfIndex[key] = ifIndex;
                        else trafficIfRetry[key] = now.AddSeconds(60);
                    }
                }
                if (ifIndex <= 0) trafficWanted = false;
            }

            PrintTrafficSample sample;
            if (!TrafficProbe.Read(ip, Config.Community, 400, trafficWanted ? ifIndex : 0, out sample))
            {
                int failures;
                quickProbeFailures.TryGetValue(key, out failures);
                failures++;
                quickProbeFailures[key] = failures;
                if (failures >= 3)
                {
                    quickProbeFailures[key] = 0;
                    quickProbeDisabledUntil[key] = now.AddSeconds(60);
                }
                return;
            }
            quickProbeFailures[key] = 0;
            RegisterPageCount(key, sample.PageCount, now, status);
            if (trafficWanted && sample.HasTraffic)
            {
                ProcessTraffic(key, sample, now, status);
            }
        }

        private void ProcessTraffic(string key, PrintTrafficSample sample, DateTime now, PrinterStatus status)
        {
            long previousOctets = 0;
            long previousUcast = 0;
            DateTime previousAt = DateTime.MinValue;
            bool hasPrevious = lastTrafficOctets.TryGetValue(key, out previousOctets);
            hasPrevious = hasPrevious && lastTrafficUcast.TryGetValue(key, out previousUcast);
            hasPrevious = hasPrevious && lastTrafficAt.TryGetValue(key, out previousAt);

            if (hasPrevious)
            {
                double elapsed = (now - previousAt).TotalSeconds;
                if (elapsed < 0.2) elapsed = 0.2;
                long deltaOctets = sample.InOctets - previousOctets;
                if (deltaOctets < 0) deltaOctets += 4294967296L; // Counter32 wrap
                long deltaUcast = sample.InUcastPkts - previousUcast;
                if (deltaUcast < 0) deltaUcast += 4294967296L;

                // A print job from any computer shows up as a burst of inbound unicast data.
                // Our own polling contributes only ~1 packet/s, so require a real burst.
                if (elapsed <= 2.5 && deltaOctets >= 6000 && deltaUcast >= 6)
                {
                    networkActivityUntil[key] = now.AddSeconds(6);
                    lastNetworkPrintAt[key] = now;
                    lastNetworkRate[key] = deltaOctets / elapsed;
                }
            }

            lastTrafficOctets[key] = sample.InOctets;
            lastTrafficUcast[key] = sample.InUcastPkts;
            lastTrafficAt[key] = now;

            DateTime until;
            if (networkActivityUntil.TryGetValue(key, out until) && now < until)
            {
                status.NetworkPrinting = true;
                double rate;
                if (lastNetworkRate.TryGetValue(key, out rate)) status.NetworkPrintRate = (int)Math.Round(rate);
            }
        }

        private void RegisterPageCount(string key, long count, DateTime now, PrinterStatus status)
        {
            if (count <= 0) return;
            long previous;
            if (!lastPageCounts.TryGetValue(key, out previous))
            {
                lastPageCounts[key] = count;
                return;
            }
            if (count <= previous) return;
            int delta = (int)(count - previous);
            lastPageCounts[key] = count;

            // The printer's life counter can lag tens of seconds behind a local print job.
            // Don't report that delayed update as a separate "device-side" printing event.
            DateTime lastLocal;
            if (lastLocalPrintAt.TryGetValue(key, out lastLocal) && (now - lastLocal).TotalSeconds < 120)
            {
                return;
            }
            DateTime lastNetwork;
            if (lastNetworkPrintAt.TryGetValue(key, out lastNetwork) && (now - lastNetwork).TotalSeconds < 120)
            {
                return;
            }

            lastPrintDelta[key] = delta;
            lastPrintAt[key] = now;
            printActivityUntil[key] = now.AddSeconds(8);
            if (status != null)
            {
                status.DevicePrinting = true;
                status.PrintPagesDelta = delta;
                status.LastPrintActivity = now;
            }
        }

        private static void SortPrinters(List<PrinterStatus> printers)
        {
            printers.Sort(delegate(PrinterStatus a, PrinterStatus b)
            {
                if (a.IsVirtual != b.IsVirtual) return a.IsVirtual ? 1 : -1;
                if (a.IsDefault != b.IsDefault) return a.IsDefault ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
