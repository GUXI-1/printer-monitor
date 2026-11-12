// SNMP v2c/v1 client + Printer MIB (RFC 3805) collector.
// Pure .NET sockets, no external dependencies.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PrinterMonitor
{
    internal enum SnmpValueType
    {
        Integer = 0,
        OctetString = 1,
        ObjectIdentifier = 2,
        IpAddress = 3,
        Counter32 = 4,
        Gauge32 = 5,
        TimeTicks = 6,
        Counter64 = 7,
        Null = 8,
        NoSuchObject = 9,
        NoSuchInstance = 10,
        EndOfMibView = 11,
        Unknown = 12
    }

    internal sealed class SnmpVarBind
    {
        public string Oid = string.Empty;
        public SnmpValueType Type = SnmpValueType.Unknown;
        public long LongValue;
        public ulong ULongValue;
        public string Text = string.Empty;
        public string OidValue = string.Empty;

        public bool HasValue
        {
            get
            {
                return Type != SnmpValueType.NoSuchObject && Type != SnmpValueType.NoSuchInstance
                    && Type != SnmpValueType.EndOfMibView && Type != SnmpValueType.Unknown
                    && Type != SnmpValueType.Null;
            }
        }

        public string DisplayValue
        {
            get
            {
                switch (Type)
                {
                    case SnmpValueType.Integer:
                    case SnmpValueType.Counter32:
                    case SnmpValueType.Gauge32:
                    case SnmpValueType.TimeTicks:
                        return LongValue.ToString();
                    case SnmpValueType.Counter64:
                        return ULongValue.ToString();
                    case SnmpValueType.OctetString:
                    case SnmpValueType.IpAddress:
                        return Text;
                    case SnmpValueType.ObjectIdentifier:
                        return OidValue;
                    default:
                        return string.Empty;
                }
            }
        }
    }

    internal sealed class SnmpException : Exception
    {
        public int ErrorStatus;
        public SnmpException(string message) : base(message) { }
        public SnmpException(string message, int errorStatus) : base(message) { ErrorStatus = errorStatus; }
    }

    internal static class Ber
    {
        public static byte[] Length(int n)
        {
            if (n < 0x80) return new byte[] { (byte)n };
            List<byte> b = new List<byte>();
            int x = n;
            while (x > 0) { b.Insert(0, (byte)(x & 0xFF)); x >>= 8; }
            b.Insert(0, (byte)(0x80 | b.Count));
            return b.ToArray();
        }

        public static byte[] Tlv(byte tag, byte[] body)
        {
            byte[] len = Length(body.Length);
            byte[] outBytes = new byte[1 + len.Length + body.Length];
            outBytes[0] = tag;
            Array.Copy(len, 0, outBytes, 1, len.Length);
            Array.Copy(body, 0, outBytes, 1 + len.Length, body.Length);
            return outBytes;
        }

        public static byte[] Integer(long v)
        {
            if (v == 0) return Tlv(0x02, new byte[] { 0 });
            List<byte> b = new List<byte>();
            long x = v;
            while (x > 0) { b.Insert(0, (byte)(x & 0xFF)); x >>= 8; }
            if ((b[0] & 0x80) != 0) b.Insert(0, 0);
            return Tlv(0x02, b.ToArray());
        }

        public static byte[] OctetString(byte[] data)
        {
            return Tlv(0x04, data);
        }

        public static byte[] Oid(string dotted)
        {
            string[] parts = dotted.Trim('.').Split('.');
            if (parts.Length < 2) throw new ArgumentException("invalid OID: " + dotted);
            List<byte> body = new List<byte>();
            int first = int.Parse(parts[0]);
            int second = int.Parse(parts[1]);
            body.Add((byte)(first * 40 + second));
            for (int i = 2; i < parts.Length; i++)
            {
                ulong v;
                if (!ulong.TryParse(parts[i], out v)) throw new ArgumentException("invalid OID arc: " + dotted);
                if (v == 0) { body.Add(0); continue; }
                List<byte> stack = new List<byte>();
                while (v > 0) { stack.Insert(0, (byte)(v & 0x7F)); v >>= 7; }
                for (int j = 0; j < stack.Count - 1; j++) stack[j] = (byte)(stack[j] | 0x80);
                body.AddRange(stack);
            }
            return Tlv(0x06, body.ToArray());
        }

        public static byte[] Concat(List<byte[]> parts)
        {
            int total = 0;
            for (int i = 0; i < parts.Count; i++) total += parts[i].Length;
            byte[] outBytes = new byte[total];
            int pos = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                Array.Copy(parts[i], 0, outBytes, pos, parts[i].Length);
                pos += parts[i].Length;
            }
            return outBytes;
        }

        public static byte[] Sequence(List<byte[]> items)
        {
            return Tlv(0x30, Concat(items));
        }
    }

    internal sealed class BerReader
    {
        private readonly byte[] data;
        private int pos;

        public BerReader(byte[] data)
        {
            this.data = data;
            this.pos = 0;
        }

        public bool HasData { get { return pos < data.Length; } }

        public byte[] ReadTlv(out byte tag)
        {
            if (pos + 2 > data.Length) throw new FormatException("truncated BER");
            tag = data[pos++];
            int len = data[pos++];
            if ((len & 0x80) != 0)
            {
                int n = len & 0x7F;
                if (n == 0 || n > 4 || pos + n > data.Length) throw new FormatException("bad BER length");
                len = 0;
                for (int i = 0; i < n; i++) len = (len << 8) | data[pos++];
            }
            if (len < 0 || pos + len > data.Length) throw new FormatException("bad BER length value");
            byte[] body = new byte[len];
            Array.Copy(data, pos, body, 0, len);
            pos += len;
            return body;
        }

        public static long DecodeSigned(byte[] body)
        {
            if (body.Length == 0) return 0;
            long v = 0;
            for (int i = 0; i < body.Length; i++) v = (v << 8) | (long)body[i];
            if ((body[0] & 0x80) != 0 && body.Length < 8) v -= (long)1 << (8 * body.Length);
            return v;
        }

        public static ulong DecodeUnsigned(byte[] body)
        {
            ulong v = 0;
            for (int i = 0; i < body.Length; i++) v = (v << 8) | (ulong)body[i];
            return v;
        }

        public static string DecodeOid(byte[] body)
        {
            if (body.Length == 0) return string.Empty;
            StringBuilder sb = new StringBuilder();
            sb.Append(body[0] / 40).Append('.').Append(body[0] % 40);
            ulong v = 0;
            for (int i = 1; i < body.Length; i++)
            {
                v = (v << 7) | (ulong)(body[i] & 0x7F);
                if ((body[i] & 0x80) == 0)
                {
                    sb.Append('.').Append(v);
                    v = 0;
                }
            }
            return sb.ToString();
        }
    }

    internal sealed class SnmpClient : IDisposable
    {
        private readonly IPAddress address;
        private readonly int port;
        private Socket socket;
        private int requestIdBase = 0x2000;
        private readonly object sync = new object();

        public string Community;
        public int TimeoutMs;
        public int Retries;
        public int Version = 1; // 1 = SNMPv2c, 0 = SNMPv1
        public string LastError = string.Empty;

        public SnmpClient(string ip, string community, int timeoutMs, int retries)
        {
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr)) throw new SnmpException("无效的打印机 IP: " + ip);
            address = addr;
            port = 161;
            Community = community;
            TimeoutMs = timeoutMs;
            Retries = retries;
        }

        private void EnsureSocket()
        {
            lock (sync)
            {
                if (socket != null) return;
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect(new IPEndPoint(address, port));
            }
        }

        private int NextRequestId()
        {
            lock (sync)
            {
                requestIdBase = (requestIdBase + 1) & 0x3FFFFFFF;
                if (requestIdBase == 0) requestIdBase = 1;
                return requestIdBase;
            }
        }

        private byte[] BuildRequest(byte pduTag, List<string> oids, int field1, int field2, int requestId)
        {
            List<byte[]> vbs = new List<byte[]>();
            for (int i = 0; i < oids.Count; i++)
            {
                List<byte[]> pair = new List<byte[]>();
                pair.Add(Ber.Oid(oids[i]));
                pair.Add(Ber.Tlv(0x05, new byte[0]));
                vbs.Add(Ber.Sequence(pair));
            }
            List<byte[]> pduParts = new List<byte[]>();
            pduParts.Add(Ber.Integer(requestId));
            pduParts.Add(Ber.Integer(field1));
            pduParts.Add(Ber.Integer(field2));
            pduParts.Add(Ber.Sequence(vbs));
            byte[] pdu = Ber.Tlv(pduTag, Ber.Concat(pduParts));

            List<byte[]> msgParts = new List<byte[]>();
            msgParts.Add(Ber.Integer(Version));
            msgParts.Add(Ber.OctetString(Encoding.ASCII.GetBytes(Community)));
            msgParts.Add(pdu);
            return Ber.Sequence(msgParts);
        }

        private List<SnmpVarBind> Exchange(byte[] message, int requestId)
        {
            EnsureSocket();
            for (int attempt = 0; attempt <= Retries; attempt++)
            {
                try
                {
                    socket.Send(message);
                }
                catch (Exception ex)
                {
                    throw new SnmpException("SNMP 发送失败: " + ex.Message);
                }

                DateTime deadline = DateTime.UtcNow.AddMilliseconds(TimeoutMs);
                while (true)
                {
                    int remain = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (remain <= 0) break;
                    if (remain > TimeoutMs) remain = TimeoutMs;
                    try
                    {
                        socket.ReceiveTimeout = remain;
                        byte[] buffer = new byte[65535];
                        int n = socket.Receive(buffer);
                        if (n <= 0) continue;
                        byte[] packet = new byte[n];
                        Array.Copy(buffer, packet, n);
                        List<SnmpVarBind> result = ParseResponse(packet, requestId);
                        if (result != null) return result;
                    }
                    catch (SocketException ex)
                    {
                        if (ex.SocketErrorCode == SocketError.TimedOut
                            || ex.SocketErrorCode == SocketError.WouldBlock
                            || ex.SocketErrorCode == SocketError.ConnectionReset)
                        {
                            break; // retry
                        }
                        throw new SnmpException("SNMP 通信失败: " + ex.Message);
                    }
                    catch (SnmpException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        // malformed / unrelated datagram: ignore and keep waiting
                    }
                }
            }
            throw new SnmpException("SNMP 超时（" + TimeoutMs + " ms × " + (Retries + 1) + " 次）");
        }

        private List<SnmpVarBind> ParseResponse(byte[] packet, int expectedRequestId)
        {
            byte tag;
            BerReader reader = new BerReader(packet);
            byte[] outer = reader.ReadTlv(out tag);
            if (tag != 0x30) throw new FormatException("not an SNMP message");

            BerReader msg = new BerReader(outer);
            byte[] versionBody = msg.ReadTlv(out tag);
            if (tag != 0x02) throw new FormatException("bad version");
            long version = BerReader.DecodeSigned(versionBody);
            if (version != 0 && version != 1) throw new FormatException("unsupported SNMP version");

            msg.ReadTlv(out tag); // community
            byte[] pdu = msg.ReadTlv(out tag);
            if (tag != 0xA2) throw new SnmpException("unexpected SNMP PDU tag 0x" + tag.ToString("X2"));

            BerReader pduReader = new BerReader(pdu);
            long requestId = BerReader.DecodeSigned(pduReader.ReadTlv(out tag));
            long errorStatus = BerReader.DecodeSigned(pduReader.ReadTlv(out tag));
            pduReader.ReadTlv(out tag); // error index
            byte[] varbindList = pduReader.ReadTlv(out tag);
            if ((int)requestId != expectedRequestId) return null; // stale response
            if (errorStatus != 0)
            {
                throw new SnmpException("SNMP 错误 " + ErrorStatusText((int)errorStatus) + " (" + errorStatus + ")", (int)errorStatus);
            }

            List<SnmpVarBind> result = new List<SnmpVarBind>();
            BerReader listReader = new BerReader(varbindList);
            while (listReader.HasData)
            {
                byte[] vbBody = listReader.ReadTlv(out tag);
                if (tag != 0x30) continue;
                BerReader vb = new BerReader(vbBody);
                byte[] oidBody = vb.ReadTlv(out tag);
                byte[] valueBody = vb.ReadTlv(out tag);
                SnmpVarBind item = new SnmpVarBind();
                item.Oid = BerReader.DecodeOid(oidBody);
                switch (tag)
                {
                    case 0x02:
                        item.Type = SnmpValueType.Integer;
                        item.LongValue = BerReader.DecodeSigned(valueBody);
                        break;
                    case 0x04:
                        item.Type = SnmpValueType.OctetString;
                        item.Text = DecodePrintable(valueBody);
                        break;
                    case 0x06:
                        item.Type = SnmpValueType.ObjectIdentifier;
                        item.OidValue = BerReader.DecodeOid(valueBody);
                        break;
                    case 0x40:
                        item.Type = SnmpValueType.IpAddress;
                        item.Text = valueBody.Length == 4
                            ? valueBody[0] + "." + valueBody[1] + "." + valueBody[2] + "." + valueBody[3]
                            : BitConverter.ToString(valueBody);
                        break;
                    case 0x41:
                        item.Type = SnmpValueType.Counter32;
                        item.LongValue = (long)BerReader.DecodeUnsigned(valueBody);
                        break;
                    case 0x42:
                        item.Type = SnmpValueType.Gauge32;
                        item.LongValue = (long)BerReader.DecodeUnsigned(valueBody);
                        break;
                    case 0x43:
                        item.Type = SnmpValueType.TimeTicks;
                        item.LongValue = (long)BerReader.DecodeUnsigned(valueBody);
                        break;
                    case 0x46:
                        item.Type = SnmpValueType.Counter64;
                        item.ULongValue = BerReader.DecodeUnsigned(valueBody);
                        break;
                    case 0x05:
                        item.Type = SnmpValueType.Null;
                        break;
                    case 0x80:
                        item.Type = SnmpValueType.NoSuchObject;
                        break;
                    case 0x81:
                        item.Type = SnmpValueType.NoSuchInstance;
                        break;
                    case 0x82:
                        item.Type = SnmpValueType.EndOfMibView;
                        break;
                    default:
                        item.Type = SnmpValueType.Unknown;
                        break;
                }
                result.Add(item);
            }
            return result;
        }

        private static string DecodePrintable(byte[] body)
        {
            // printers often mix UTF-8 / Latin-1 / ASCII; use a tolerant decoding
            try
            {
                string utf8 = Encoding.UTF8.GetString(body);
                int bad = 0;
                for (int i = 0; i < utf8.Length; i++) if (utf8[i] == '\uFFFD') bad++;
                if (bad == 0) return utf8.TrimEnd('\0');
            }
            catch (Exception) { }
            char[] chars = new char[body.Length];
            for (int i = 0; i < body.Length; i++) chars[i] = (char)body[i];
            return new string(chars).TrimEnd('\0');
        }

        private static string ErrorStatusText(int status)
        {
            switch (status)
            {
                case 1: return "tooBig";
                case 2: return "noSuchName";
                case 3: return "badValue";
                case 4: return "readOnly";
                case 5: return "genErr";
                default: return "unknown";
            }
        }

        public List<SnmpVarBind> Get(params string[] oids)
        {
            List<string> list = new List<string>(oids);
            int id = NextRequestId();
            byte[] message = BuildRequest(0xA0, list, 0, 0, id);
            return Exchange(message, id);
        }

        public List<SnmpVarBind> GetNext(string oid)
        {
            List<string> list = new List<string>();
            list.Add(oid);
            int id = NextRequestId();
            byte[] message = BuildRequest(0xA1, list, 0, 0, id);
            return Exchange(message, id);
        }

        public List<SnmpVarBind> GetBulk(string oid, int maxRepetitions)
        {
            List<string> list = new List<string>();
            list.Add(oid);
            int id = NextRequestId();
            byte[] message = BuildRequest(0xA5, list, 0, maxRepetitions, id);
            return Exchange(message, id);
        }

        /// <summary>Walk all rows under the given subtree (lexicographic, SNMP GETBULK with GETNEXT fallback).</summary>
        public List<SnmpVarBind> Walk(string baseOid, int maxRows)
        {
            List<SnmpVarBind> rows = new List<SnmpVarBind>();
            string current = baseOid;
            bool bulkMode = true;
            int guard = 0;
            while (rows.Count < maxRows && guard++ < 500)
            {
                List<SnmpVarBind> batch;
                if (bulkMode && Version == 1)
                {
                    try
                    {
                        batch = GetBulk(current, Math.Min(40, Math.Max(1, maxRows - rows.Count)));
                    }
                    catch (SnmpException ex)
                    {
                        if (ex.ErrorStatus != 0 || ex.Message.IndexOf("超时", StringComparison.Ordinal) >= 0)
                        {
                            Version = 0;
                            bulkMode = false;
                            continue;
                        }
                        throw;
                    }
                }
                else
                {
                    batch = GetNext(current);
                }

                bool stop = false;
                for (int i = 0; i < batch.Count; i++)
                {
                    SnmpVarBind vb = batch[i];
                    if (vb.Type == SnmpValueType.EndOfMibView || vb.Type == SnmpValueType.NoSuchObject
                        || vb.Type == SnmpValueType.NoSuchInstance)
                    {
                        stop = true;
                        break;
                    }
                    if (!IsInSubtree(vb.Oid, baseOid))
                    {
                        stop = true;
                        break;
                    }
                    rows.Add(vb);
                    current = vb.Oid;
                    if (rows.Count >= maxRows)
                    {
                        stop = true;
                        break;
                    }
                }
                if (stop) break;
            }
            return rows;
        }

        public static bool IsInSubtree(string oid, string baseOid)
        {
            return oid == baseOid || oid.StartsWith(baseOid + ".", StringComparison.Ordinal);
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (socket != null)
                {
                    try { socket.Close(); } catch (Exception) { }
                    socket = null;
                }
            }
        }
    }

    /// <summary>Collects a complete printer status snapshot via the Printer MIB.</summary>
    internal static class SnmpCollector
    {
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";
        public const string OidSysLocation = "1.3.6.1.2.1.1.6.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";
        public const string OidHrDeviceStatus = "1.3.6.1.2.1.25.3.2.1.5.1";
        public const string OidHrPrinterStatus = "1.3.6.1.2.1.25.3.5.1.1.1";
        public const string OidMarkerLifeCount = "1.3.6.1.2.1.43.10.2.1.4.1.1";
        public const string OidMarkerCounterUnit = "1.3.6.1.2.1.43.10.2.1.3.1.1";
        public const string SuppliesTable = "1.3.6.1.2.1.43.11.1.1";
        public const string InputTable = "1.3.6.1.2.1.43.8.2.1";
        public const string OutputTable = "1.3.6.1.2.1.43.9.2.1";
        public const string AlertTable = "1.3.6.1.2.1.43.18.1.1";
        public const string IfTable = "1.3.6.1.2.1.2.2.1";
        public const string OidIfInOctets = "1.3.6.1.2.1.2.2.1.10";
        public const string OidIfInUcastPkts = "1.3.6.1.2.1.2.2.1.11";
        public const string OidIfInNUcastPkts = "1.3.6.1.2.1.2.2.1.12";

        public static SnmpStatus Collect(string ip, AppConfig config)
        {
            SnmpClient client = new SnmpClient(ip, config.Community, config.SnmpTimeoutMs, config.SnmpRetries);
            DateTime started = DateTime.Now;
            try
            {
                SnmpStatus status = new SnmpStatus();
                status.Ip = ip;
                status.Community = config.Community;
                status.CollectedAt = started;

                List<SnmpVarBind> scalars = client.Get(
                    OidSysDescr, OidSysName, OidSysLocation, OidSysUpTime,
                    OidHrDeviceStatus, OidHrPrinterStatus, OidMarkerLifeCount, OidMarkerCounterUnit);
                for (int i = 0; i < scalars.Count; i++)
                {
                    SnmpVarBind vb = scalars[i];
                    if (vb.Oid == OidSysDescr) status.Model = vb.DisplayValue.Trim();
                    else if (vb.Oid == OidSysName) status.SysName = vb.DisplayValue.Trim();
                    else if (vb.Oid == OidSysLocation) status.Location = vb.DisplayValue.Trim();
                    else if (vb.Oid == OidSysUpTime && vb.HasValue) status.UpTimeSec = vb.LongValue / 100.0;
                    else if (vb.Oid == OidHrDeviceStatus && vb.HasValue) status.HrDeviceStatus = (int)vb.LongValue;
                    else if (vb.Oid == OidHrPrinterStatus && vb.HasValue) status.HrPrinterStatus = (int)vb.LongValue;
                    else if (vb.Oid == OidMarkerLifeCount && vb.HasValue) status.PageCount = vb.LongValue;
                    else if (vb.Oid == OidMarkerCounterUnit && vb.HasValue) status.CounterUnit = (int)vb.LongValue;
                }

                status.Supplies = BuildSupplies(client.Walk(SuppliesTable, 300), SuppliesTable);
                status.Trays = BuildTrays(client.Walk(InputTable, 300), InputTable);
                status.OutputTrays = BuildOutputTrays(client.Walk(OutputTable, 200), OutputTable);
                status.Alerts = BuildAlerts(client.Walk(AlertTable, 500), AlertTable);

                int critical = 0, warning = 0;
                for (int i = 0; i < status.Alerts.Count; i++)
                {
                    if (status.Alerts[i].Severity == 3) critical++;
                    else if (status.Alerts[i].Severity == 4 || status.Alerts[i].Severity == 5) warning++;
                }
                status.CriticalAlerts = critical;
                status.WarningAlerts = warning;
                status.Responded = true;
                status.Error = string.Empty;

                if (config.WebStatusEnabled && status.Model.IndexOf("SHARP", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        status.Web = SharpWeb.Fetch(ip, Math.Max(800, config.SnmpTimeoutMs));
                    }
                    catch (Exception ex)
                    {
                        DeviceWebStatus web = new DeviceWebStatus();
                        web.Ip = ip;
                        web.Responded = false;
                        web.Error = ex.Message;
                        status.Web = web;
                    }
                }
                return status;
            }
            finally
            {
                client.Dispose();
            }
        }

        /// <summary>Run a quick SNMP probe, returns true when the agent answers.</summary>
        public static bool Probe(string ip, string community, int timeoutMs, out string error)
        {
            error = string.Empty;
            SnmpClient client = new SnmpClient(ip, community, timeoutMs, 0);
            try
            {
                List<SnmpVarBind> r = client.Get(OidSysDescr);
                return r.Count > 0 && r[0].HasValue;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                client.Dispose();
            }
        }

        /// <summary>Lightweight single-value read of the printer's life page counter (fast printing detection).</summary>
        public static bool TryReadPageCount(string ip, string community, int timeoutMs, out long pageCount)
        {
            pageCount = 0;
            SnmpClient client = new SnmpClient(ip, community, timeoutMs, 0);
            try
            {
                List<SnmpVarBind> result = client.Get(OidMarkerLifeCount);
                if (result.Count > 0 && result[0].HasValue)
                {
                    pageCount = result[0].LongValue;
                    return pageCount > 0;
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                client.Dispose();
            }
            return false;
        }

        private sealed class TableRow
        {
            public string Index;
            public Dictionary<string, SnmpVarBind> Columns = new Dictionary<string, SnmpVarBind>();
            public int GetInt(string column)
            {
                SnmpVarBind vb;
                if (!Columns.TryGetValue(column, out vb)) return -1;
                if (!vb.HasValue) return -1;
                return (int)vb.LongValue;
            }
            public string GetText(string column)
            {
                SnmpVarBind vb;
                if (!Columns.TryGetValue(column, out vb)) return string.Empty;
                return vb.DisplayValue;
            }
        }

        private static List<TableRow> GroupTable(List<SnmpVarBind> rows, string baseOid)
        {
            Dictionary<string, TableRow> map = new Dictionary<string, TableRow>();
            for (int i = 0; i < rows.Count; i++)
            {
                SnmpVarBind vb = rows[i];
                if (!vb.Oid.StartsWith(baseOid + ".", StringComparison.Ordinal)) continue;
                string suffix = vb.Oid.Substring(baseOid.Length + 1);
                int dot = suffix.IndexOf('.');
                if (dot < 0) continue;
                string column = suffix.Substring(0, dot);
                string index = suffix.Substring(dot + 1);
                TableRow row;
                if (!map.TryGetValue(index, out row))
                {
                    row = new TableRow();
                    row.Index = index;
                    map[index] = row;
                }
                row.Columns[column] = vb;
            }
            List<TableRow> list = new List<TableRow>(map.Values);
            list.Sort(CompareIndex);
            return list;
        }

        private static int CompareIndex(TableRow a, TableRow b)
        {
            string[] pa = a.Index.Split('.');
            string[] pb = b.Index.Split('.');
            int n = Math.Min(pa.Length, pb.Length);
            for (int i = 0; i < n; i++)
            {
                int va, vb;
                if (!int.TryParse(pa[i], out va)) va = 0;
                if (!int.TryParse(pb[i], out vb)) vb = 0;
                if (va != vb) return va.CompareTo(vb);
            }
            return pa.Length.CompareTo(pb.Length);
        }

        private static List<SupplyStatus> BuildSupplies(List<SnmpVarBind> rows, string baseOid)
        {
            List<SupplyStatus> result = new List<SupplyStatus>();
            List<TableRow> table = GroupTable(rows, baseOid);
            for (int i = 0; i < table.Count; i++)
            {
                TableRow row = table[i];
                SupplyStatus s = new SupplyStatus();
                s.Index = row.Index;
                s.Class = row.GetInt("4");
                s.Type = row.GetInt("5");
                s.Description = row.GetText("6").Trim();
                s.Unit = row.GetInt("7");
                int max = row.GetInt("8");
                int level = row.GetInt("9");
                s.MaxCapacity = max > 0 ? (int?)max : null;
                s.Level = level >= 0 ? (int?)level : null;
                if (string.IsNullOrEmpty(s.Description)) s.Description = "耗材 " + row.Index;
                s.TypeText = MibText.SupplyType(s.Type);
                result.Add(s);
            }
            return result;
        }

        private static List<TrayStatus> BuildTrays(List<SnmpVarBind> rows, string baseOid)
        {
            List<TrayStatus> result = new List<TrayStatus>();
            List<TableRow> table = GroupTable(rows, baseOid);
            for (int i = 0; i < table.Count; i++)
            {
                TableRow row = table[i];
                TrayStatus t = new TrayStatus();
                t.Index = row.Index;
                t.Type = row.GetInt("2");
                t.CapacityUnit = row.GetInt("8");
                int max = row.GetInt("9");
                int level = row.GetInt("10");
                t.MaxCapacity = max > 0 ? (int?)max : null;
                t.Level = level >= 0 ? (int?)level : null;
                t.Status = row.GetInt("11");
                t.MediaName = row.GetText("12").Trim();
                t.Name = row.GetText("13").Trim();
                t.Description = row.GetText("18").Trim();
                if (string.IsNullOrEmpty(t.Name)) t.Name = t.Description;
                if (string.IsNullOrEmpty(t.Name)) t.Name = "纸盒 " + row.Index;
                t.TypeText = MibText.InputType(t.Type);
                result.Add(t);
            }
            return result;
        }

        private static List<OutputTrayStatus> BuildOutputTrays(List<SnmpVarBind> rows, string baseOid)
        {
            List<OutputTrayStatus> result = new List<OutputTrayStatus>();
            List<TableRow> table = GroupTable(rows, baseOid);
            for (int i = 0; i < table.Count; i++)
            {
                TableRow row = table[i];
                string name = row.GetText("7").Trim();
                if (name.Length == 0) name = row.GetText("12").Trim();
                int max = row.GetInt("4");
                int remaining = row.GetInt("5");
                int status = row.GetInt("6");
                if (name.Length == 0 && max <= 0 && remaining < 0) continue;
                OutputTrayStatus tray = new OutputTrayStatus();
                tray.Name = name.Length > 0 ? name : ("输出托盘 " + row.Index);
                tray.MaxCapacity = max > 0 ? (int?)max : null;
                tray.RemainingCapacity = remaining >= 0 ? (int?)remaining : null;
                tray.Status = status;
                tray.StatusText = MibText.AuxStatus(status);
                if (tray.MaxCapacity.HasValue && tray.RemainingCapacity.HasValue && tray.MaxCapacity.Value > 0)
                {
                    tray.PercentKnown = true;
                    tray.PercentFull = Math.Max(0, Math.Min(100,
                        100.0 * (tray.MaxCapacity.Value - tray.RemainingCapacity.Value) / tray.MaxCapacity.Value));
                    tray.IsFull = tray.RemainingCapacity.Value <= 0;
                }
                tray.State = tray.IsFull ? "已满" : tray.StatusText;
                result.Add(tray);
            }
            return result;
        }

        private static List<AlertStatus> BuildAlerts(List<SnmpVarBind> rows, string baseOid)
        {
            List<AlertStatus> result = new List<AlertStatus>();
            List<TableRow> table = GroupTable(rows, baseOid);
            for (int i = 0; i < table.Count; i++)
            {
                TableRow row = table[i];
                AlertStatus a = new AlertStatus();
                a.Index = row.Index;
                a.Severity = row.GetInt("2");
                a.Training = row.GetInt("3");
                a.Group = row.GetInt("4");
                a.GroupIndex = row.GetInt("5");
                a.Location = row.GetInt("6");
                a.Code = row.GetInt("7");
                a.Description = row.GetText("8").Trim();
                int time = row.GetInt("9");
                a.TimeTicks = time;
                a.SeverityText = MibText.AlertSeverity(a.Severity);
                a.GroupText = MibText.AlertGroup(a.Group);
                a.CodeText = MibEnums.Get(MibEnums.AlertCode, a.Code);
                if (string.IsNullOrEmpty(a.Description)) a.Description = a.CodeText;
                result.Add(a);
            }
            return result;
        }
    }

    internal sealed class PrintTrafficSample
    {
        public long PageCount;
        public long InOctets;
        public long InUcastPkts;
        public long InNUcastPkts;
        public bool HasTraffic;
    }

    /// <summary>
    /// Reads the printer's Ethernet interface counters. Print data sent to the printer
    /// (from any computer) is visible as a burst of inbound unicast bytes/packets.
    /// </summary>
    internal static class TrafficProbe
    {
        /// <summary>Find the active Ethernet/Wi-Fi interface index of the printer.</summary>
        public static int DiscoverInterface(string ip, string community, int timeoutMs)
        {
            SnmpClient client = new SnmpClient(ip, community, timeoutMs, 0);
            try
            {
                List<SnmpVarBind> rows = client.Walk(SnmpCollector.IfTable, 400);
                Dictionary<string, int> types = new Dictionary<string, int>();
                Dictionary<string, int> oper = new Dictionary<string, int>();
                Dictionary<string, long> speed = new Dictionary<string, long>();
                string baseOid = SnmpCollector.IfTable + ".";
                for (int i = 0; i < rows.Count; i++)
                {
                    SnmpVarBind vb = rows[i];
                    if (!vb.Oid.StartsWith(baseOid, StringComparison.Ordinal)) continue;
                    string suffix = vb.Oid.Substring(baseOid.Length);
                    int dot = suffix.IndexOf('.');
                    if (dot <= 0) continue;
                    string column = suffix.Substring(0, dot);
                    string index = suffix.Substring(dot + 1);
                    if (column == "3") types[index] = (int)vb.LongValue;
                    else if (column == "8") oper[index] = (int)vb.LongValue;
                    else if (column == "5") speed[index] = vb.LongValue;
                }
                int best = 0;
                long bestSpeed = -1;
                foreach (KeyValuePair<string, int> pair in types)
                {
                    int ifType = pair.Value;
                    int status;
                    if (!oper.TryGetValue(pair.Key, out status) || status != 1) continue;
                    bool isEthernet = ifType == 6 || ifType == 71 || ifType == 1;
                    if (!isEthernet) continue;
                    long s;
                    speed.TryGetValue(pair.Key, out s);
                    if (s > bestSpeed)
                    {
                        bestSpeed = s;
                        int parsed;
                        if (int.TryParse(pair.Key, out parsed)) best = parsed;
                    }
                }
                return best;
            }
            catch (Exception)
            {
                return 0;
            }
            finally
            {
                client.Dispose();
            }
        }

        /// <summary>Single request: page counter + inbound traffic counters.</summary>
        public static bool Read(string ip, string community, int timeoutMs, int ifIndex, out PrintTrafficSample sample)
        {
            sample = new PrintTrafficSample();
            SnmpClient client = new SnmpClient(ip, community, timeoutMs, 0);
            try
            {
                List<string> oids = new List<string>();
                oids.Add(SnmpCollector.OidMarkerLifeCount);
                if (ifIndex > 0)
                {
                    oids.Add(SnmpCollector.OidIfInOctets + "." + ifIndex);
                    oids.Add(SnmpCollector.OidIfInUcastPkts + "." + ifIndex);
                    oids.Add(SnmpCollector.OidIfInNUcastPkts + "." + ifIndex);
                }
                List<SnmpVarBind> result = client.Get(oids.ToArray());
                for (int i = 0; i < result.Count; i++)
                {
                    SnmpVarBind vb = result[i];
                    if (!vb.HasValue) continue;
                    if (vb.Oid == SnmpCollector.OidMarkerLifeCount) sample.PageCount = vb.LongValue;
                    else if (ifIndex > 0 && vb.Oid == SnmpCollector.OidIfInOctets + "." + ifIndex)
                    {
                        sample.InOctets = vb.LongValue;
                        sample.HasTraffic = true;
                    }
                    else if (ifIndex > 0 && vb.Oid == SnmpCollector.OidIfInUcastPkts + "." + ifIndex)
                    {
                        sample.InUcastPkts = vb.LongValue;
                        sample.HasTraffic = true;
                    }
                    else if (ifIndex > 0 && vb.Oid == SnmpCollector.OidIfInNUcastPkts + "." + ifIndex)
                    {
                        sample.InNUcastPkts = vb.LongValue;
                    }
                }
                return sample.PageCount > 0;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                client.Dispose();
            }
        }
    }
}


