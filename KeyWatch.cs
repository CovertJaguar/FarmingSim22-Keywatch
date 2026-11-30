// FS22 KeyWatch - global key / wheel-button press listener for Farming Simulator 22.
// Watches keyboard, mouse, XInput pads and raw HID devices, resolves each press
// against inputBinding.xml, and appends machine-readable events to events.log.
//
// Build: see build.ps1 (csc, .NET Framework 4.x, C# 5 syntax only).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Xml;

namespace Fs22KeyWatch
{
    internal static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYUP = 0x0105;

        public const int WM_INPUT = 0x00FF;

        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_XBUTTONUP = 0x020C;

        public const uint RID_INPUT = 0x10000003;
        public const uint RIDI_DEVICENAME = 0x20000007;
        public const int RIM_TYPEHID = 2;

        public const uint RIDEV_INPUTSINK = 0x00000100;
        public const uint RIDEV_DEVNOTIFY = 0x00002000;

        public const ushort HID_USAGE_PAGE_GENERIC = 0x01;
        public const ushort HID_USAGE_GENERIC_JOYSTICK = 0x04;
        public const ushort HID_USAGE_GENERIC_GAMEPAD = 0x05;
        public const ushort HID_USAGE_GENERIC_MULTIAXIS = 0x08;

        public const int HIDP_STATUS_SUCCESS = 0x00110000;

        public const uint GENERIC_READ = 0x80000000;
        public const uint FILE_SHARE_READ = 0x00000001;
        public const uint FILE_SHARE_WRITE = 0x00000002;
        public const uint OPEN_EXISTING = 3;

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICELIST
        {
            public IntPtr hDevice;
            public uint dwType;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public int ptX;
            public int ptY;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        public delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputDeviceList(IntPtr pRawInputDeviceList, ref uint puiNumDevices, uint cbSize);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, IntPtr pData, ref uint pcbSize);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, StringBuilder pData, ref uint pcbSize);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("hid.dll")]
        public static extern bool HidD_GetPreparsedData(IntPtr hDevice, out IntPtr preparsedData);

        [DllImport("hid.dll")]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll")]
        public static extern bool HidD_GetAttributes(IntPtr hDevice, ref HIDD_ATTRIBUTES attributes);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        public static extern bool HidD_GetProductString(IntPtr hDevice, StringBuilder buffer, int bufferLength);

        [DllImport("hid.dll")]
        public static extern bool HidD_GetInputReport(IntPtr hDevice, byte[] reportBuffer, int reportBufferLength);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr preparsedData, ref HIDP_CAPS capabilities);

        [DllImport("hid.dll")]
        public static extern int HidP_MaxUsageListLength(int reportType, ushort usagePage, IntPtr preparsedData);

        [DllImport("hid.dll")]
        public static extern int HidP_GetUsages(int reportType, ushort usagePage, ushort linkCollection,
            ushort[] usageList, ref int usageLength, IntPtr preparsedData, byte[] report, int reportLength);

        [DllImport("hid.dll")]
        public static extern int HidP_GetUsageValue(int reportType, ushort usagePage, ushort linkCollection,
            ushort usage, out ushort usageValue, IntPtr preparsedData, byte[] report, int reportLength);

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_BUTTON_CAPS
        {
            public ushort UsagePage;
            public byte ReportID;
            public byte IsAlias;
            public ushort BitField;
            public ushort LinkCollection;
            public ushort LinkUsage;
            public ushort LinkUsagePage;
            public byte IsRange;
            public byte IsString;
            public byte IsDesignator;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 10)]
            public uint[] Reserved;
            public ushort UsageMin;
            public ushort UsageMax;
            public ushort StringMin;
            public ushort StringMax;
            public ushort DesignatorMin;
            public ushort DesignatorMax;
            public ushort DataIndexMin;
            public ushort DataIndexMax;
        }

        [DllImport("hid.dll")]
        public static extern int HidP_GetButtonCaps(int reportType, [Out] HIDP_BUTTON_CAPS[] buttonCaps,
            ref ushort buttonCapsLength, IntPtr preparsedData);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode,
            IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("xinput1_4.dll")]
        public static extern uint XInputGetState(uint dwUserIndex, ref XINPUT_STATE pState);
    }

    internal sealed class BindingEntry
    {
        public string Action;
        public string Device;
        public string Input;
        public int Index;
        public bool Chord;
    }

    internal sealed class BindingStore
    {
        public string FilePath;
        private DateTime _stamp;
        public readonly List<BindingEntry> Entries = new List<BindingEntry>();
        public readonly List<string> Devices = new List<string>();
        public readonly Dictionary<string, string> DevicePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool LoadIfChanged()
        {
            DateTime t = File.GetLastWriteTimeUtc(FilePath);
            if (t == _stamp) return false;
            Load();
            return true;
        }

        public void Load()
        {
            // Parse into temporary collections and swap only on success: FS22 rewrites
            // inputBinding.xml on exit, so a failed read must keep the last good bindings.
            XmlDocument doc = new XmlDocument();
            doc.Load(FilePath);

            XmlNodeList actions = doc.SelectNodes("/inputBinding/actionBinding");
            if (actions == null) throw new InvalidDataException("No actionBinding nodes in " + FilePath);

            List<BindingEntry> entries = new List<BindingEntry>();
            foreach (XmlNode node in actions)
            {
                XmlAttribute actionAttr = node.Attributes["action"];
                if (actionAttr == null) continue;
                string action = actionAttr.Value;

                foreach (XmlNode b in node.ChildNodes)
                {
                    if (b.Name != "binding") continue;
                    string dev = b.Attributes["device"] != null ? b.Attributes["device"].Value : "";
                    string input = b.Attributes["input"] != null ? b.Attributes["input"].Value : "";
                    int index = 1;
                    if (b.Attributes["index"] != null) int.TryParse(b.Attributes["index"].Value, out index);

                    List<string> tokens = Tokenize(input);
                    if (tokens.Count == 0) continue;

                    entries.Add(new BindingEntry
                    {
                        Action = action,
                        Device = dev,
                        Input = input,
                        Index = index,
                        Chord = tokens.Count > 1
                    });
                }
            }

            List<string> devices = new List<string>();
            Dictionary<string, string> devicePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (BindingEntry e in entries)
            {
                if (!devices.Contains(e.Device)) devices.Add(e.Device);
            }

            foreach (string dev in devices)
            {
                string path = DecodeDevicePath(dev);
                if (path != null) devicePaths[dev] = path;
            }

            Entries.Clear();
            Entries.AddRange(entries);
            Devices.Clear();
            Devices.AddRange(devices);
            DevicePaths.Clear();
            foreach (KeyValuePair<string, string> kv in devicePaths) DevicePaths[kv.Key] = kv.Value;

            _stamp = File.GetLastWriteTimeUtc(FilePath);
        }

        public static List<string> Tokenize(string input)
        {
            List<string> list = new List<string>();
            if (input == null) return list;
            string[] parts = input.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string p in parts)
            {
                if (p.StartsWith("KEY_", StringComparison.OrdinalIgnoreCase) ||
                    p.StartsWith("BUTTON_", StringComparison.OrdinalIgnoreCase) ||
                    p.StartsWith("MOUSE_BUTTON_", StringComparison.OrdinalIgnoreCase) ||
                    p.StartsWith("MOUSE_ALT_", StringComparison.OrdinalIgnoreCase))
                {
                    list.Add(p);
                }
            }
            return list;
        }

        // FS22 device ids look like:  <index>_<VID>-<PID>-<VERSION>-<base64(device interface path)>
        public static string DecodeDevicePath(string device)
        {
            if (string.IsNullOrEmpty(device)) return null;
            int us = device.IndexOf('_');
            if (us <= 0 || us >= device.Length - 1) return null;
            string prefix = device.Substring(0, us);
            int dummy;
            if (!int.TryParse(prefix, out dummy)) return null;

            string rest = device.Substring(us + 1);
            int dash1 = rest.IndexOf('-');
            int dash2 = dash1 > 0 ? rest.IndexOf('-', dash1 + 1) : -1;
            int dash3 = dash2 > 0 ? rest.IndexOf('-', dash2 + 1) : -1;
            if (dash3 < 0) return null;

            string b64 = rest.Substring(dash3 + 1);
            try
            {
                byte[] bytes = Convert.FromBase64String(b64);
                return Encoding.UTF8.GetString(bytes).TrimEnd('\0').Trim();
            }
            catch
            {
                return null;
            }
        }

        public string FindDeviceAttr(string path)
        {
            foreach (KeyValuePair<string, string> kv in DevicePaths)
            {
                if (string.Equals(kv.Value, path, StringComparison.OrdinalIgnoreCase))
                    return kv.Key;
            }
            return null;
        }

        public List<BindingEntry> Match(string deviceAttr, string fsInput)
        {
            List<BindingEntry> result = new List<BindingEntry>();
            foreach (BindingEntry e in Entries)
            {
                if (!string.Equals(e.Device, deviceAttr, StringComparison.OrdinalIgnoreCase)) continue;
                if (!Tokenize(e.Input).Any(t => string.Equals(t, fsInput, StringComparison.OrdinalIgnoreCase))) continue;
                result.Add(e);
            }
            return result;
        }

        // Every multi-input binding on this device that includes the given input.
        public List<BindingEntry> MatchChordCandidates(string deviceAttr, string input)
        {
            List<BindingEntry> result = new List<BindingEntry>();
            foreach (BindingEntry e in Entries)
            {
                if (!string.Equals(e.Device, deviceAttr, StringComparison.OrdinalIgnoreCase)) continue;
                List<string> tokens = Tokenize(e.Input);
                if (tokens.Count < 2) continue;
                if (!tokens.Any(t => string.Equals(t, input, StringComparison.OrdinalIgnoreCase))) continue;
                result.Add(e);
            }
            return result;
        }

        // All inputs of the binding must currently be down.
        public List<BindingEntry> MatchChords(string deviceAttr, HashSet<string> down)
        {
            List<BindingEntry> result = new List<BindingEntry>();
            if (down == null) return result;

            foreach (BindingEntry e in Entries)
            {
                if (!string.Equals(e.Device, deviceAttr, StringComparison.OrdinalIgnoreCase)) continue;
                List<string> tokens = Tokenize(e.Input);
                if (tokens.Count < 2) continue;

                bool all = true;
                foreach (string t in tokens)
                {
                    if (!down.Contains(t)) { all = false; break; }
                }
                if (all) result.Add(e);
            }
            return result;
        }

        public List<BindingEntry> MatchAnyDevice(string fsInput)
        {
            List<BindingEntry> result = new List<BindingEntry>();
            foreach (BindingEntry e in Entries)
            {
                if (!Tokenize(e.Input).Any(t => string.Equals(t, fsInput, StringComparison.OrdinalIgnoreCase))) continue;
                if (result.Any(r => r.Action == e.Action && r.Device == e.Device)) continue;
                result.Add(e);
            }
            return result;
        }
    }

    internal sealed class ButtonInfo
    {
        public int Physical;
        public int Logical;
        public string Label;
    }

    internal sealed class DeviceMap
    {
        public string FileName;
        public string VendorId;
        public string ProductId;
        public string VersionId;
        public string Category;
        public readonly List<string> Keywords = new List<string>();
        public readonly Dictionary<int, ButtonInfo> Buttons = new Dictionary<int, ButtonInfo>();

        public static List<DeviceMap> LoadAll(string directory)
        {
            List<DeviceMap> maps = new List<DeviceMap>();
            if (!Directory.Exists(directory)) return maps;

            foreach (string file in Directory.GetFiles(directory, "*.xml"))
            {
                try
                {
                    XmlDocument doc = new XmlDocument();
                    doc.Load(file);

                    XmlNode root = doc.DocumentElement;
                    if (root == null || root.Name != "deviceMapping") continue;

                    DeviceMap map = new DeviceMap();
                    map.FileName = Path.GetFileName(file);

                    XmlNode key = doc.SelectSingleNode("/deviceMapping/productKey");
                    if (key == null) continue;
                    if (key.Attributes["vendorId"] != null) map.VendorId = key.Attributes["vendorId"].Value.Trim();
                    if (key.Attributes["productId"] != null) map.ProductId = key.Attributes["productId"].Value.Trim();
                    if (key.Attributes["versionId"] != null) map.VersionId = key.Attributes["versionId"].Value.Trim();

                    XmlNode cat = doc.SelectSingleNode("/deviceMapping/category");
                    if (cat != null) map.Category = cat.InnerText.Trim();

                    XmlNodeList kws = doc.SelectNodes("/deviceMapping/productName/keyword");
                    if (kws != null)
                    {
                        foreach (XmlNode k in kws)
                        {
                            if (k.Attributes["text"] != null) map.Keywords.Add(k.Attributes["text"].Value);
                        }
                    }

                    XmlNodeList buttons = doc.SelectNodes("/deviceMapping/buttonMappings/buttonMapping");
                    if (buttons != null)
                    {
                        foreach (XmlNode btn in buttons)
                        {
                            int physical, logical;
                            if (!int.TryParse(GetAttr(btn, "physical"), out physical)) continue;
                            if (!int.TryParse(GetAttr(btn, "logical"), out logical)) continue;
                            ButtonInfo info = new ButtonInfo();
                            info.Physical = physical;
                            info.Logical = logical;
                            info.Label = GetAttr(btn, "label");
                            map.Buttons[physical] = info;
                        }
                    }

                    maps.Add(map);
                }
                catch
                {
                    // Ignore malformed device mappings.
                }
            }

            return maps;
        }

        private static string GetAttr(XmlNode node, string name)
        {
            return node.Attributes[name] != null ? node.Attributes[name].Value : null;
        }

        public static DeviceMap FindFor(List<DeviceMap> maps, ushort vid, ushort pid, ushort version)
        {
            List<DeviceMap> candidates = maps.Where(m =>
                string.Equals(m.VendorId, vid.ToString("X4"), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(m.ProductId, pid.ToString("X4"), StringComparison.OrdinalIgnoreCase)).ToList();

            if (candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];

            string versionHex = version.ToString("X4");
            foreach (DeviceMap m in candidates)
            {
                if (string.Equals(m.VersionId, versionHex, StringComparison.OrdinalIgnoreCase)) return m;
            }
            foreach (DeviceMap m in candidates)
            {
                if (string.IsNullOrEmpty(m.VersionId)) return m;
            }
            return candidates[0];
        }
    }

    internal sealed class HidInfo
    {
        public string Path;
        public IntPtr Handle = IntPtr.Zero;
        public IntPtr Preparsed = IntPtr.Zero;
        public ushort Vid;
        public ushort Pid;
        public ushort Version;
        public string Product;
        public int MaxButtons;
        public int InputReportLength;
        public int LinkCollections;
        public DeviceMap Map;
        public string FsDeviceAttr;
        public readonly HashSet<int> Down = new HashSet<int>();
        public readonly HashSet<byte> ButtonReports = new HashSet<byte>();
        public readonly Dictionary<byte, HashSet<int>> ByReport = new Dictionary<byte, HashSet<int>>();
        public bool UsesReportIds;
        public bool FirstReportProcessed;
        public int HatValue = -1;
        public string LastRaw = "";
        public int DebugAxisPrints;

        public string DisplayName = "";
    }

    internal sealed class ChordHint
    {
        public BindingEntry Binding;
        public List<string> Missing = new List<string>();
    }

    internal sealed class WatchEvent
    {
        public string Kind = "press";
        public string Source = "";
        public string DeviceAttr = "";
        public string DeviceName = "";
        public string Vid = "";
        public string Pid = "";
        public string Version = "";
        public string Category = "";
        public int Physical = -1;
        public int Logical = -1;
        public int Usage = -1;
        public int MaxButton = -1;
        public string Label = "";
        public bool HasMapping;
        public string FsInput = "";
        public string FsInputAlt = "";
        public string Note = "";
        public List<BindingEntry> Bindings = new List<BindingEntry>();
        public List<BindingEntry> BindingsAlt = new List<BindingEntry>();
        public List<BindingEntry> Chords = new List<BindingEntry>();
        public List<ChordHint> ChordCandidates = new List<ChordHint>();
    }

    internal static class Program
    {
        private static string _bindingsPath;
        private static string _devicesDir;
        private static string _outDir;
        private static double _lifetimeSeconds = 0;
        private static bool _includeInjected;
        private static bool _dumpOnly;
        private static bool _layoutOnly;
        private static bool _showMouseWheel;
        private static bool _showMouseClicks;

        private static readonly BindingStore Bindings = new BindingStore();
        private static List<DeviceMap> _deviceMaps = new List<DeviceMap>();
        private static readonly List<HidInfo> HidDevices = new List<HidInfo>();
        private static readonly Dictionary<long, HidInfo> HidByHandle = new Dictionary<long, HidInfo>();
        private static readonly Dictionary<string, HidInfo> HidByPath = new Dictionary<string, HidInfo>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> UnknownHidPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _debugInput;
        private static bool _firstHidReportLogged;

        private static IntPtr _kbHook = IntPtr.Zero;
        private static IntPtr _mouseHook = IntPtr.Zero;
        private static Native.LowLevelProc _kbProc;
        private static Native.LowLevelProc _mouseProc;

        private static readonly HashSet<int> KbDown = new HashSet<int>();
        private static readonly HashSet<string> Stuck = new HashSet<string>();
        private static readonly List<string> StuckDescriptions = new List<string>();
        private static readonly Dictionary<string, HashSet<string>> IgnoredInputs = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, HashSet<string>> DownByDevice = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DateTime> LastEmit = new Dictionary<string, DateTime>();
        private static readonly object WriteLock = new object();
        private static readonly Dictionary<string, DateTime> ProblemLogTimes = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static long _eventsEmitted;
        private static DateTime _lastDiag = DateTime.UtcNow;

        private static DateTime _startedAt;
        private static bool _baseline = true;
        private static Timer _timer;
        private static uint[] _xinputPrev = new uint[4];
        private static DateTime _lastXInputPoll = DateTime.MinValue;
        private static bool _xinputUnavailable;

        private static string EventsFile { get { return Path.Combine(_outDir, "events.log"); } }
        private static string LastFile { get { return Path.Combine(_outDir, "last.json"); } }
        private static string LastTxtFile { get { return Path.Combine(_outDir, "last.txt"); } }
        private static string StateFile { get { return Path.Combine(_outDir, "state.json"); } }
        private static string InfoFile { get { return Path.Combine(_outDir, "devices.json"); } }
        private static string IgnoreFilePath { get { return Path.Combine(_outDir, "ignore.txt"); } }

        private const long MaxEventsLogBytes = 32L * 1024 * 1024;

        private static void RotateEventsFileIfNeeded()
        {
            try
            {
                FileInfo info = new FileInfo(EventsFile);
                if (!info.Exists || info.Length < MaxEventsLogBytes) return;

                string rotated = Path.Combine(_outDir, "events_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log");
                File.Move(EventsFile, rotated);
            }
            catch
            {
                // If rotation fails, keep appending; the next event retries.
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _bindingsPath = Path.Combine(@"Q:\Games\FarmingSimulator2022", "inputBinding.xml");
            _devicesDir = Path.Combine(@"Q:\Games\FarmingSimulator2022", "inputDevices_v2");
            _outDir = baseDir;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                switch (a.ToLowerInvariant())
                {
                    case "-bindings": _bindingsPath = args[++i]; break;
                    case "-devices": _devicesDir = args[++i]; break;
                    case "-out": _outDir = args[++i]; break;
                    case "-seconds": _lifetimeSeconds = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "-minutes": _lifetimeSeconds = double.Parse(args[++i], CultureInfo.InvariantCulture) * 60.0; break;
                    case "-injected": _includeInjected = true; break;
                    case "-debug": _debugInput = true; break;
                    case "-dump": _dumpOnly = true; break;
                    case "-layout": _layoutOnly = true; break;
                    case "-mousewheel": _showMouseWheel = true; break;
                    case "-mouseclicks": _showMouseClicks = true; break;
                    case "-mouse": _showMouseWheel = true; _showMouseClicks = true; break;
                    case "-help":
                    case "-h":
                        PrintUsage();
                        return 0;
                    default:
                        Console.WriteLine("Unknown argument: " + a);
                        PrintUsage();
                        return 2;
                }
            }

            Directory.CreateDirectory(_outDir);
            Console.OutputEncoding = Encoding.UTF8;
            try { Console.Title = "FS22 KeyWatch"; }
            catch { }

            // Keep the long-running watcher alive through transient failures (a locked
            // inputBinding.xml while FS22 rewrites it, a busy log file, a device error)
            // and leave a trail when something does go wrong.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                LogCrash("UI thread", e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                LogCrash("unhandled", e.ExceptionObject as Exception);
            };

            try
            {
                Bindings.FilePath = _bindingsPath;
                Bindings.Load();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Cannot read bindings: " + ex.Message);
                return 3;
            }

            _deviceMaps = DeviceMap.LoadAll(_devicesDir);
            string manualDir = Path.Combine(Path.GetDirectoryName(_devicesDir), "inputDevicesManual");
            if (Directory.Exists(manualDir))
            {
                List<DeviceMap> manual = DeviceMap.LoadAll(manualDir);
                manual.AddRange(_deviceMaps);
                _deviceMaps = manual;
            }
            LoadIgnoreList();
            EnumerateHidDevices();

            if (_dumpOnly)
            {
                Dump();
                return 0;
            }
            if (_layoutOnly)
            {
                PrintLayout();
                return 0;
            }

            Console.WriteLine("FS22 KeyWatch");
            Console.WriteLine("  bindings : " + _bindingsPath);
            Console.WriteLine("  devices  : " + _devicesDir + "  (" + _deviceMaps.Count + " mappings)");
            Console.WriteLine("  actions  : " + Bindings.Entries.Count);
            Console.WriteLine("  output   : " + _outDir);
            Console.WriteLine("  hid      : " + HidDevices.Count + " controller(s)");
            foreach (HidInfo h in HidDevices)
            {
                Console.WriteLine("    " + h.DisplayName + "  VID_" + h.Vid.ToString("X4") + " PID_" + h.Pid.ToString("X4") +
                    "  ver " + h.Version.ToString("X4") + "  buttons " + h.MaxButtons +
                    "  reports [" + string.Join(",", h.ButtonReports.Select(r => r.ToString()).ToArray()) + "]" +
                    (h.UsesReportIds ? " id-based" : "") +
                    "  map " + (h.Map != null ? h.Map.FileName : "(none)") +
                    "  fs " + (h.FsDeviceAttr != null ? h.FsDeviceAttr.Substring(0, Math.Min(12, h.FsDeviceAttr.Length)) + "..." : "(not in xml)"));
            }
            if (!_includeInjected) Console.WriteLine("  injected input is ignored");
            if (!_showMouseClicks) Console.WriteLine("  mouse clicks are hidden  (use -mouseclicks or -mouse to show)");
            if (!_showMouseWheel) Console.WriteLine("  mouse wheel is hidden    (use -mousewheel or -mouse to show)");
            if (IgnoredInputs.Count > 0)
            {
                foreach (KeyValuePair<string, HashSet<string>> kv in IgnoredInputs)
                {
                    string[] buttons = new string[kv.Value.Count];
                    kv.Value.CopyTo(buttons);
                    Array.Sort(buttons);
                    Console.WriteLine("  ignored  : " + kv.Key + " -> " + string.Join(", ", buttons));
                }
            }
            if (_lifetimeSeconds >= 60.0)
            {
                Console.WriteLine("  auto-stop: " + Math.Round(_lifetimeSeconds / 60.0) + " minutes (use -minutes 0 to disable)");
            }
            else if (_lifetimeSeconds > 0)
            {
                Console.WriteLine("  auto-stop: " + Math.Round(_lifetimeSeconds) + " seconds");
            }
            else
            {
                Console.WriteLine("  auto-stop: disabled (runs until closed)");
            }

            Console.WriteLine();
            Console.WriteLine("Press keys / wheel buttons. Events go to events.log; press Ctrl+C or close this window to stop.");
            Console.WriteLine("-------------------------------------------------------------------------------");
            Console.WriteLine("Each press is shown as:");
            Console.WriteLine("    T248   E4+  (physical 20)");
            Console.WriteLine("             BUTTON_27    ->  action currently bound in inputBinding.xml");
            Console.WriteLine("             chord BUTTON_14 + BUTTON_12  ->  action for the combination");
            Console.WriteLine("Use -layout to print the whole wheel map.");
            Console.WriteLine();

            _startedAt = DateTime.UtcNow;

            HiddenForm form = new HiddenForm();
            Application.Run(form);

            Shutdown();
            return 0;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("FS22KeyWatch [-bindings path] [-devices dir] [-out dir] [-seconds N | -minutes N] [-dump] [-layout] [-injected] [-mouse] [-mouseclicks] [-mousewheel] [-debug]");
        }

        private static void EnumerateHidDevices()
        {
            uint count = 0;
            int listSize = Marshal.SizeOf(typeof(Native.RAWINPUTDEVICELIST));
            Native.GetRawInputDeviceList(IntPtr.Zero, ref count, (uint)listSize);
            if (count == 0) return;

            IntPtr buffer = Marshal.AllocHGlobal((int)count * listSize);
            try
            {
                uint written = count;
                if (Native.GetRawInputDeviceList(buffer, ref written, (uint)listSize) == uint.MaxValue) return;

                for (int i = 0; i < written; i++)
                {
                    IntPtr item = new IntPtr(buffer.ToInt64() + i * listSize);
                    Native.RAWINPUTDEVICELIST list = (Native.RAWINPUTDEVICELIST)Marshal.PtrToStructure(item, typeof(Native.RAWINPUTDEVICELIST));
                    if (list.dwType != Native.RIM_TYPEHID) continue;

                    string path = GetDeviceName(list.hDevice);
                    if (string.IsNullOrEmpty(path)) continue;

                    HidInfo info = OpenHid(path);
                    if (info == null) continue;

                    info.FsDeviceAttr = Bindings.FindDeviceAttr(path);
                    HidDevices.Add(info);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static string GetDeviceName(IntPtr device)
        {
            uint size = 0;
            Native.GetRawInputDeviceInfo(device, Native.RIDI_DEVICENAME, IntPtr.Zero, ref size);
            if (size == 0) return null;

            StringBuilder sb = new StringBuilder((int)size + 1);
            uint written = size + 1;
            if (Native.GetRawInputDeviceInfo(device, Native.RIDI_DEVICENAME, sb, ref written) == uint.MaxValue) return null;
            return sb.ToString();
        }

        private static HidInfo OpenHid(string path)
        {
            IntPtr handle = Native.CreateFile(path, Native.GENERIC_READ,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return null;

            IntPtr preparsed;
            if (!Native.HidD_GetPreparsedData(handle, out preparsed))
            {
                Native.CloseHandle(handle);
                return null;
            }

            Native.HIDP_CAPS caps = new Native.HIDP_CAPS();
            caps.Reserved = new ushort[17];
            if (Native.HidP_GetCaps(preparsed, ref caps) != Native.HIDP_STATUS_SUCCESS)
            {
                Native.HidD_FreePreparsedData(preparsed);
                Native.CloseHandle(handle);
                return null;
            }

            bool isController = caps.UsagePage == Native.HID_USAGE_PAGE_GENERIC &&
                (caps.Usage == Native.HID_USAGE_GENERIC_JOYSTICK ||
                 caps.Usage == Native.HID_USAGE_GENERIC_GAMEPAD ||
                 caps.Usage == Native.HID_USAGE_GENERIC_MULTIAXIS);

            if (!isController || caps.NumberInputButtonCaps == 0)
            {
                Native.HidD_FreePreparsedData(preparsed);
                Native.CloseHandle(handle);
                return null;
            }

            HidInfo info = new HidInfo();
            info.Path = path;
            info.Handle = handle;
            info.Preparsed = preparsed;
            info.MaxButtons = Native.HidP_MaxUsageListLength(0, 9, preparsed);
            info.InputReportLength = caps.InputReportByteLength;
            info.LinkCollections = caps.NumberLinkCollectionNodes;

            Native.HIDD_ATTRIBUTES attrs = new Native.HIDD_ATTRIBUTES();
            attrs.Size = Marshal.SizeOf(typeof(Native.HIDD_ATTRIBUTES));
            if (Native.HidD_GetAttributes(handle, ref attrs))
            {
                info.Vid = attrs.VendorID;
                info.Pid = attrs.ProductID;
                info.Version = attrs.VersionNumber;
            }

            StringBuilder product = new StringBuilder(256);
            if (Native.HidD_GetProductString(handle, product, product.Capacity * 2))
            {
                info.Product = product.ToString();
            }

            info.Map = DeviceMap.FindFor(_deviceMaps, info.Vid, info.Pid, info.Version);

            ushort buttonCapsCount = caps.NumberInputButtonCaps;
            if (buttonCapsCount > 0)
            {
                Native.HIDP_BUTTON_CAPS[] buttonCaps = new Native.HIDP_BUTTON_CAPS[buttonCapsCount];
                ushort length = buttonCapsCount;
                if (Native.HidP_GetButtonCaps(0, buttonCaps, ref length, preparsed) == Native.HIDP_STATUS_SUCCESS)
                {
                    for (int i = 0; i < length; i++) info.ButtonReports.Add(buttonCaps[i].ReportID);
                }
            }
            info.UsesReportIds = info.ButtonReports.Any(r => r != 0);

            string nice = info.Product;
            if (string.IsNullOrWhiteSpace(nice) || nice.Trim().Length <= 4)
            {
                nice = null;
                if (info.Map != null && info.Map.Keywords.Count > 0) nice = info.Map.Keywords[0].ToUpperInvariant();
            }
            if (nice == null) nice = "HID";
            info.DisplayName = nice.Trim() + " " + info.Vid.ToString("X4") + ":" + info.Pid.ToString("X4");

            HidByHandle[handle.ToInt64()] = info;
            HidByPath[path] = info;
            return info;
        }

        internal static void OnHandleReady(IntPtr handle)
        {
            _kbProc = KbHook;
            _mouseProc = MouseHook;
            IntPtr module = Native.GetModuleHandle(null);

            _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, module, 0);
            _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, module, 0);
            if (_kbHook == IntPtr.Zero) Console.Error.WriteLine("Keyboard hook failed: " + Marshal.GetLastWin32Error());

            Native.RAWINPUTDEVICE[] rid = new Native.RAWINPUTDEVICE[3];
            rid[0].usUsagePage = Native.HID_USAGE_PAGE_GENERIC;
            rid[0].usUsage = Native.HID_USAGE_GENERIC_JOYSTICK;
            rid[0].dwFlags = Native.RIDEV_INPUTSINK;
            rid[0].hwndTarget = handle;
            rid[1].usUsagePage = Native.HID_USAGE_PAGE_GENERIC;
            rid[1].usUsage = Native.HID_USAGE_GENERIC_GAMEPAD;
            rid[1].dwFlags = Native.RIDEV_INPUTSINK;
            rid[1].hwndTarget = handle;
            rid[2].usUsagePage = Native.HID_USAGE_PAGE_GENERIC;
            rid[2].usUsage = Native.HID_USAGE_GENERIC_MULTIAXIS;
            rid[2].dwFlags = Native.RIDEV_INPUTSINK;
            rid[2].hwndTarget = handle;

            if (!Native.RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE))))
                Console.Error.WriteLine("Raw input registration failed: " + Marshal.GetLastWin32Error());

            PrimeKeyboardState();
            PrimeHidState();
            WriteState();

            _timer = new Timer();
            _timer.Interval = 500;
            _timer.Tick += delegate
            {
                try
                {
                    if (_baseline && (DateTime.UtcNow - _startedAt).TotalSeconds >= 2.0)
                    {
                        _baseline = false;
                        PrintBaselineSummary();
                    }

                    if (Bindings.LoadIfChanged())
                    {
                        Console.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] reloaded bindings (" + Bindings.Entries.Count + " actions)");
                    }

                    PollXInput();

                    if ((DateTime.UtcNow - _lastDiag).TotalMinutes >= 10.0)
                    {
                        _lastDiag = DateTime.UtcNow;
                        WriteDiagnostics();
                    }

                    if (_lifetimeSeconds > 0 && (DateTime.UtcNow - _startedAt).TotalSeconds >= _lifetimeSeconds)
                    {
                        Console.WriteLine("Time limit reached, stopping.");
                        Application.Exit();
                    }
                }
                catch (Exception ex)
                {
                    // FS22 rewrites inputBinding.xml on exit; reading it mid-write must not kill us.
                    ReportProblem("timer", ex);
                }
            };
            _timer.Start();
        }

        private static void LoadIgnoreList()
        {
            if (!File.Exists(IgnoreFilePath))
            {
                File.WriteAllText(IgnoreFilePath,
                    "# FS22 KeyWatch ignore list\r\n" +
                    "# Format:  VVVV:PPPP  BUTTON_28, BUTTON_29, BUTTON_30\r\n" +
                    "# Listed inputs are never reported (mode switches, seat sensors, ...).\r\n" +
                    "# X52 Pro mode switch M1/M2/M3 (one is always on):\r\n" +
                    "06A3:0762  BUTTON_28, BUTTON_29, BUTTON_30\r\n",
                    Encoding.UTF8);
            }

            IgnoredInputs.Clear();
            foreach (string raw in File.ReadAllLines(IgnoreFilePath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;

                string[] parts = line.Split(new char[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;

                string key = parts[0].Trim().ToUpperInvariant();
                HashSet<string> set;
                if (!IgnoredInputs.TryGetValue(key, out set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    IgnoredInputs[key] = set;
                }

                foreach (string token in parts[1].Split(new char[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    set.Add(token.Trim().ToUpperInvariant());
                }
            }
        }

        private static bool IsIgnored(WatchEvent ev)
        {
            HashSet<string> set;
            if (ev.Source == "mouse")
            {
                if (IgnoredInputs.TryGetValue("MOUSE", out set) && set.Contains(ev.FsInput)) return true;

                bool wheel = string.Equals(ev.FsInput, "MOUSE_BUTTON_WHEEL_UP", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(ev.FsInput, "MOUSE_BUTTON_WHEEL_DOWN", StringComparison.OrdinalIgnoreCase);
                if (wheel) return !_showMouseWheel;
                return !_showMouseClicks;
            }
            if (ev.Source == "keyboard")
            {
                return IgnoredInputs.TryGetValue("KEYBOARD", out set) && set.Contains(ev.FsInput);
            }

            if (ev.Source != "hid" || ev.Vid.Length == 0) return false;
            if (!IgnoredInputs.TryGetValue(ev.Vid + ":" + ev.Pid, out set)) return false;
            return set.Contains(ev.FsInput);
        }

        private static HashSet<string> DownSet(string device)
        {
            if (device == null) device = "";
            HashSet<string> set;
            if (!DownByDevice.TryGetValue(device, out set))
            {
                set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                DownByDevice[device] = set;
            }
            return set;
        }

        private static string FsButtonName(HidInfo h, int usage)
        {
            ButtonInfo info;
            if (h.Map != null && h.Map.Buttons.TryGetValue(usage - 1, out info))
                return "BUTTON_" + (info.Logical + 1).ToString(CultureInfo.InvariantCulture);
            return "BUTTON_" + usage.ToString(CultureInfo.InvariantCulture);
        }

        private static int MaxFsButton(HidInfo h)
        {
            if (h.Map != null)
            {
                int max = 0;
                foreach (ButtonInfo b in h.Map.Buttons.Values)
                {
                    if (b.Logical + 1 > max) max = b.Logical + 1;
                }
                if (max > 0) return max;
            }
            return h.MaxButtons;
        }

        private static bool InputsWithinRange(string input, int max)
        {
            if (max <= 0) return true;
            foreach (string token in BindingStore.Tokenize(input))
            {
                if (!token.StartsWith("BUTTON_", StringComparison.OrdinalIgnoreCase)) continue;
                int number;
                if (!int.TryParse(token.Substring(7), out number)) continue;
                if (number < 1 || number > max) return false;
            }
            return true;
        }

        private static void PrintBaselineSummary()
        {
            Console.WriteLine();
            if (StuckDescriptions.Count == 0)
            {
                Console.WriteLine("Baseline: no inputs were already held.");
            }
            else
            {
                Console.WriteLine("Baseline: " + StuckDescriptions.Count + " input(s) were already held (ignored while they stay held):");
                foreach (string d in StuckDescriptions) Console.WriteLine("   - " + d);
            }
            Console.WriteLine();
        }

        private static void Shutdown()
        {
            if (_timer != null) _timer.Stop();
            if (_kbHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_kbHook);
            if (_mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_mouseHook);
            foreach (HidInfo h in HidDevices)
            {
                if (h.Preparsed != IntPtr.Zero) Native.HidD_FreePreparsedData(h.Preparsed);
                if (h.Handle != IntPtr.Zero) Native.CloseHandle(h.Handle);
            }
        }

        private static void PrimeKeyboardState()
        {
            for (int vk = 0x07; vk <= 0xFE; vk++)
            {
                if ((Native.GetAsyncKeyState(vk) & 0x8000) == 0) continue;
                string fs = MapVk(vk, true);
                if (!fs.StartsWith("KEY_", StringComparison.Ordinal)) continue;
                KbDown.Add(vk);
                WatchEvent ev = new WatchEvent();
                ev.Kind = "held";
                ev.Source = "keyboard";
                ev.DeviceAttr = "KB_MOUSE_DEFAULT";
                ev.DeviceName = "keyboard";
                ev.FsInput = fs;
                ev.Bindings = Bindings.Match("KB_MOUSE_DEFAULT", fs);
                ev.Note = "already down when watcher started";
                Emit(ev, false);
            }
        }

        private static void PrimeHidState()
        {
            foreach (HidInfo h in HidDevices)
            {
                byte[] report = new byte[h.InputReportLength];
                bool got = false;
                for (byte id = 0; id < 8 && !got; id++)
                {
                    report[0] = id;
                    got = Native.HidD_GetInputReport(h.Handle, report, report.Length);
                }
                if (!got) continue;

                List<int> pressed = ReadUsages(h, report, report.Length);
                foreach (int usage in pressed)
                {
                    h.Down.Add(usage);
                    int physical = usage - 1;
                    WatchEvent ev = BuildHidEvent(h, usage, physical, "held");
                    if (ev == null) continue;
                    ev.Note = "already down when watcher started";
                    Emit(ev, false);
                }
            }
        }

        private static void PollXInput()
        {
            if (_xinputUnavailable) return;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastXInputPoll).TotalMilliseconds < 15) return;
            _lastXInputPoll = now;

            for (uint i = 0; i < 4; i++)
            {
                Native.XINPUT_STATE state = new Native.XINPUT_STATE();
                uint rc;
                try
                {
                    rc = Native.XInputGetState(i, ref state);
                }
                catch (DllNotFoundException)
                {
                    _xinputUnavailable = true;
                    return;
                }
                catch (EntryPointNotFoundException)
                {
                    _xinputUnavailable = true;
                    return;
                }

                if (rc != 0)
                {
                    _xinputPrev[i] = 0;
                    continue;
                }

                uint buttons = state.Gamepad.wButtons;
                uint changed = buttons ^ _xinputPrev[i];
                if (changed == 0) continue;

                for (int bit = 0; bit < 16; bit++)
                {
                    uint mask = 1u << bit;
                    if ((changed & mask) == 0) continue;

                    string label;
                    string fsInput;
                    if (!XInputButtonMap((ushort)mask, out label, out fsInput))
                    {
                        label = "bit" + bit;
                        fsInput = "BUTTON_" + (bit + 1).ToString(CultureInfo.InvariantCulture);
                    }

                    bool down = (buttons & mask) != 0;
                    WatchEvent ev = new WatchEvent();
                    ev.Source = "xinput";
                    ev.Kind = down ? (_baseline ? "held" : "press") : "release";
                    ev.DeviceAttr = i.ToString(CultureInfo.InvariantCulture) + "_XINPUT_GAMEPAD";
                    ev.DeviceName = "XInput pad " + i;
                    ev.Label = label;
                    ev.FsInput = fsInput;
                    ev.Bindings = Bindings.Match(ev.DeviceAttr, fsInput);
                    if (down) DownSet(ev.DeviceAttr).Add(fsInput);
                    else DownSet(ev.DeviceAttr).Remove(fsInput);
                    Emit(ev, down && !_baseline);
                }

                _xinputPrev[i] = buttons;
            }
        }

        private static bool XInputButtonMap(ushort mask, out string label, out string fsInput)
        {
            // FS22 names XInput buttons BUTTON_1.. in the order A, B, X, Y, LB, RB, Back, Start, LS, RS.
            switch (mask)
            {
                case 0x1000: label = "A"; fsInput = "BUTTON_1"; return true;
                case 0x2000: label = "B"; fsInput = "BUTTON_2"; return true;
                case 0x4000: label = "X"; fsInput = "BUTTON_3"; return true;
                case 0x8000: label = "Y"; fsInput = "BUTTON_4"; return true;
                case 0x0100: label = "LB"; fsInput = "BUTTON_5"; return true;
                case 0x0200: label = "RB"; fsInput = "BUTTON_6"; return true;
                case 0x0020: label = "Back"; fsInput = "BUTTON_7"; return true;
                case 0x0010: label = "Start"; fsInput = "BUTTON_8"; return true;
                case 0x0040: label = "LS"; fsInput = "BUTTON_9"; return true;
                case 0x0080: label = "RS"; fsInput = "BUTTON_10"; return true;
                case 0x0001: label = "D-Up"; fsInput = "BUTTON_17"; return true;
                case 0x0002: label = "D-Down"; fsInput = "BUTTON_19"; return true;
                case 0x0004: label = "D-Left"; fsInput = "BUTTON_20"; return true;
                case 0x0008: label = "D-Right"; fsInput = "BUTTON_18"; return true;
            }
            label = null;
            fsInput = null;
            return false;
        }

        private static IntPtr KbHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                return KbHookCore(nCode, wParam, lParam);
            }
            catch (Exception ex)
            {
                ReportProblem("keyboard hook", ex);
                return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }
        }

        private static IntPtr KbHookCore(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                Native.KBDLLHOOKSTRUCT data = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                bool injected = (data.flags & 0x10) != 0;
                int msg = wParam.ToInt32();

                if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)
                {
                    if (!injected || _includeInjected)
                    {
                        int vk = (int)data.vkCode;
                        if (KbDown.Add(vk))
                        {
                            bool extended = (data.flags & 0x01) != 0;
                            string fs = MapVk(vk, extended);
                            WatchEvent ev = new WatchEvent();
                            ev.Source = "keyboard";
                            ev.Kind = _baseline ? "held" : "press";
                            ev.DeviceAttr = "KB_MOUSE_DEFAULT";
                            ev.DeviceName = "keyboard";
                            ev.FsInput = fs;
                            ev.Bindings = Bindings.Match("KB_MOUSE_DEFAULT", fs);
                            DownSet("KB_MOUSE_DEFAULT").Add(fs);
                            Emit(ev, !_baseline);
                        }
                    }
                }
                else if (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                {
                    KbDown.Remove((int)data.vkCode);
                    DownSet("KB_MOUSE_DEFAULT").Remove(MapVk((int)data.vkCode, (data.flags & 0x01) != 0));
                }
            }
            return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private static IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                return MouseHookCore(nCode, wParam, lParam);
            }
            catch (Exception ex)
            {
                ReportProblem("mouse hook", ex);
                return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
            }
        }

        private static IntPtr MouseHookCore(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                Native.MSLLHOOKSTRUCT data = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                bool injected = (data.flags & 0x01) != 0;
                if (!injected || _includeInjected)
                {
                    string fs = null;
                    if (msg == Native.WM_LBUTTONDOWN) fs = "MOUSE_BUTTON_LEFT";
                    else if (msg == Native.WM_RBUTTONDOWN) fs = "MOUSE_BUTTON_RIGHT";
                    else if (msg == Native.WM_MBUTTONDOWN) fs = "MOUSE_BUTTON_MIDDLE";
                    else if (msg == Native.WM_XBUTTONDOWN)
                    {
                        int button = (int)(data.mouseData >> 16);
                        fs = button == 1 ? "MOUSE_ALT_COMMAND_BUTTON" : "MOUSE_ALT_COMMAND2_BUTTON";
                    }
                    else if (msg == Native.WM_MOUSEWHEEL)
                    {
                        int delta = (short)(data.mouseData >> 16);
                        fs = delta > 0 ? "MOUSE_BUTTON_WHEEL_UP" : "MOUSE_BUTTON_WHEEL_DOWN";
                    }

                    if (fs != null)
                    {
                        WatchEvent ev = new WatchEvent();
                        ev.Source = "mouse";
                        ev.Kind = "press";
                        ev.DeviceAttr = "KB_MOUSE_DEFAULT";
                        ev.DeviceName = "mouse";
                        ev.FsInput = fs;
                        ev.Bindings = Bindings.Match("KB_MOUSE_DEFAULT", fs);
                        if (msg != Native.WM_MOUSEWHEEL) DownSet("KB_MOUSE_DEFAULT").Add(fs);
                        Emit(ev, true);
                    }
                    else
                    {
                        if (msg == Native.WM_LBUTTONUP) DownSet("KB_MOUSE_DEFAULT").Remove("MOUSE_BUTTON_LEFT");
                        else if (msg == Native.WM_RBUTTONUP) DownSet("KB_MOUSE_DEFAULT").Remove("MOUSE_BUTTON_RIGHT");
                        else if (msg == Native.WM_MBUTTONUP) DownSet("KB_MOUSE_DEFAULT").Remove("MOUSE_BUTTON_MIDDLE");
                        else if (msg == Native.WM_XBUTTONUP)
                        {
                            int button = (int)(data.mouseData >> 16);
                            DownSet("KB_MOUSE_DEFAULT").Remove(button == 1 ? "MOUSE_ALT_COMMAND_BUTTON" : "MOUSE_ALT_COMMAND2_BUTTON");
                        }
                    }
                }
            }
            return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        internal static void OnRawInput(IntPtr hRawInput)
        {
            uint size = 0;
            uint headerSize = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICELIST));
            headerSize = (uint)(IntPtr.Size == 8 ? 24 : 16);

            Native.GetRawInputData(hRawInput, Native.RID_INPUT, IntPtr.Zero, ref size, headerSize);
            if (size == 0) return;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Native.GetRawInputData(hRawInput, Native.RID_INPUT, buffer, ref size, headerSize) != size) return;

                int type = Marshal.ReadInt32(buffer, 0);
                if (type != Native.RIM_TYPEHID) return;

                IntPtr hDevice = Marshal.ReadIntPtr(buffer, 8);
                int rawOffset = IntPtr.Size == 8 ? 24 : 16;
                int sizeHid = Marshal.ReadInt32(buffer, rawOffset);
                int count = Marshal.ReadInt32(buffer, rawOffset + 4);
                if (sizeHid <= 0 || count <= 0) return;

                // Defensive bounds check: never copy past the buffer the OS filled.
                long needed = (long)rawOffset + 8 + (long)sizeHid * count;
                if (sizeHid > 8192 || count > 1024 || needed > size) return;

                HidInfo info;
                if (!HidByHandle.TryGetValue(hDevice.ToInt64(), out info))
                {
                    string deviceName = GetDeviceName(hDevice);
                    if (string.IsNullOrEmpty(deviceName) || !HidByPath.TryGetValue(deviceName, out info))
                    {
                        if (_debugInput && deviceName != null && UnknownHidPaths.Add(deviceName))
                        {
                            Console.WriteLine("[debug] WM_INPUT from unmonitored HID device: " + deviceName);
                        }
                        return;
                    }
                    HidByHandle[hDevice.ToInt64()] = info;
                }

                if (!_firstHidReportLogged)
                {
                    _firstHidReportLogged = true;
                    Console.WriteLine("[info] first HID report received from " + info.DisplayName + " (" + sizeHid + " bytes)");
                }

                for (int i = 0; i < count; i++)
                {
                    byte[] report = new byte[sizeHid];
                    Marshal.Copy(new IntPtr(buffer.ToInt64() + rawOffset + 8 + (long)i * sizeHid), report, 0, sizeHid);
                    try
                    {
                        ProcessHidReport(info, report);
                    }
                    catch (Exception ex)
                    {
                        ReportProblem("hid report", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                ReportProblem("raw input", ex);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static List<int> ReadUsages(HidInfo h, byte[] report, int length)
        {
            HashSet<int> found = new HashSet<int>();
            if (h.MaxButtons <= 0) return new List<int>();

            ushort[] usages = new ushort[h.MaxButtons + 8];
            int last = 0;
            int links = h.LinkCollections > 0 ? h.LinkCollections : 0;
            for (ushort lc = 0; lc <= links; lc++)
            {
                int count = usages.Length;
                int rc = Native.HidP_GetUsages(0, 9, lc, usages, ref count, h.Preparsed, report, length);
                if (rc != Native.HIDP_STATUS_SUCCESS)
                {
                    if (lc == 0) break;
                    continue;
                }
                for (int i = 0; i < count && i < usages.Length; i++) found.Add(usages[i]);
                last = count;
            }

            if (_debugInput && found.Count == 0 && last == 0 && h.ButtonReports.Count == 0)
            {
                Console.WriteLine("[debug] " + h.DisplayName + " report len " + length + ": " + BitConverter.ToString(report));
            }

            return found.ToList();
        }

        private static void ProcessHidReport(HidInfo h, byte[] report)
        {
            byte reportId = h.UsesReportIds && report.Length > 0 ? report[0] : (byte)0;

            if (h.UsesReportIds && !h.ButtonReports.Contains(reportId))
            {
                DebugReport(h, reportId, report, null);
                return; // this report carries no button data (axis-only report)
            }

            List<int> usages = ReadUsages(h, report, report.Length);
            DebugReport(h, reportId, report, usages);

            HashSet<int> now = new HashSet<int>(usages);
            h.ByReport[reportId] = now;

            HashSet<int> union = new HashSet<int>();
            foreach (HashSet<int> set in h.ByReport.Values) union.UnionWith(set);

            List<int> newDown = union.Where(u => !h.Down.Contains(u)).ToList();
            List<int> newUp = h.Down.Where(u => !union.Contains(u)).ToList();

            h.Down.Clear();
            foreach (int u in union) h.Down.Add(u);

            foreach (int usage in newDown)
            {
                bool first = !h.FirstReportProcessed || _baseline;
                WatchEvent ev = BuildHidEvent(h, usage, usage - 1, first ? "held" : "press");
                if (ev == null) continue;
                DownSet(h.FsDeviceAttr).Add(FsButtonName(h, usage));
                Emit(ev, !first);
            }
            h.FirstReportProcessed = true;
            foreach (int usage in newUp)
            {
                WatchEvent ev = BuildHidEvent(h, usage, usage - 1, "release");
                DownSet(h.FsDeviceAttr).Remove(FsButtonName(h, usage));
                if (ev == null) continue;
                Emit(ev, false);
            }

            int hatValue = -1;
            int links = h.LinkCollections > 0 ? h.LinkCollections : 0;
            for (ushort lc = 0; lc <= links; lc++)
            {
                ushort hat = 0;
                if (Native.HidP_GetUsageValue(0, 1, lc, 0x39, out hat, h.Preparsed, report, report.Length) != Native.HIDP_STATUS_SUCCESS) continue;
                if (hat <= 7) hatValue = (int)hat;
                break;
            }
            if (hatValue != h.HatValue)
            {
                int previous = h.HatValue;
                h.HatValue = hatValue;
                if (previous >= 0)
                {
                    foreach (int b in HatButtons[previous]) DownSet(h.FsDeviceAttr).Remove("BUTTON_" + b);
                }
                if (hatValue >= 0)
                {
                    foreach (int b in HatButtons[hatValue]) DownSet(h.FsDeviceAttr).Add("BUTTON_" + b);
                    EmitHat(h, hatValue);
                }
            }
        }

        private static readonly string[] HatNames = { "Up", "Up-Right", "Right", "Down-Right", "Down", "Down-Left", "Left", "Up-Left" };
        private static readonly int[][] HatButtons =
        {
            new int[] { 17 }, new int[] { 17, 18 }, new int[] { 18 }, new int[] { 18, 19 },
            new int[] { 19 }, new int[] { 19, 20 }, new int[] { 20 }, new int[] { 20, 17 }
        };

        private static void EmitHat(HidInfo h, int direction)
        {
            WatchEvent ev = new WatchEvent();
            ev.Kind = "press";
            ev.Source = "hat";
            ev.DeviceName = h.DisplayName;
            ev.DeviceAttr = h.FsDeviceAttr;
            ev.Vid = h.Vid.ToString("X4");
            ev.Pid = h.Pid.ToString("X4");
            ev.Label = "Hat " + HatNames[direction];
            ev.MaxButton = MaxFsButton(h);

            string[] names = new string[HatButtons[direction].Length];
            for (int i = 0; i < names.Length; i++) names[i] = "BUTTON_" + HatButtons[direction][i];
            ev.FsInput = string.Join(" ", names);

            foreach (int button in HatButtons[direction])
            {
                foreach (BindingEntry e in Bindings.Match(h.FsDeviceAttr, "BUTTON_" + button))
                {
                    if (!ev.Bindings.Contains(e)) ev.Bindings.Add(e);
                }
            }

            Emit(ev, true);
        }

        private static void DebugReport(HidInfo h, byte reportId, byte[] report, List<int> usages)
        {
            if (!_debugInput) return;
            string raw = BitConverter.ToString(report);
            if (raw == h.LastRaw) return;
            h.LastRaw = raw;

            if (usages == null)
            {
                if (h.DebugAxisPrints >= 3) return;
                h.DebugAxisPrints++;
            }

            string usageText = usages == null ? "not a button report" : "[" + string.Join(",", usages.ConvertAll(u => u.ToString()).ToArray()) + "]";
            Console.WriteLine("[debug] " + h.DisplayName + "  id=" + reportId + "  usages=" + usageText + "  " + raw);
        }

        private static WatchEvent BuildHidEvent(HidInfo h, int usage, int physical, string kind)
        {
            WatchEvent ev = new WatchEvent();
            ev.Kind = kind;
            ev.Source = "hid";
            ev.DeviceName = h.DisplayName;
            ev.DeviceAttr = h.FsDeviceAttr;
            ev.Vid = h.Vid.ToString("X4");
            ev.Pid = h.Pid.ToString("X4");
            ev.Version = h.Version.ToString("X4");
            ev.Physical = physical;
            ev.Usage = usage;
            ev.MaxButton = MaxFsButton(h);

            ButtonInfo info = null;
            if (h.Map != null)
            {
                ev.Category = h.Map.Category;
                ev.HasMapping = true;
                if (h.Map.Buttons.TryGetValue(physical, out info))
                {
                    ev.Label = info.Label;
                    ev.Logical = info.Logical;
                }
            }

            if (info != null)
            {
                // FS22 numbers mapped buttons 1-based: logical 13 (E1P) is written BUTTON_14.
                ev.FsInput = "BUTTON_" + (info.Logical + 1).ToString(CultureInfo.InvariantCulture);
                ev.FsInputAlt = "BUTTON_" + info.Logical.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                ev.FsInput = "BUTTON_" + usage.ToString(CultureInfo.InvariantCulture);
                ev.FsInputAlt = "BUTTON_" + physical.ToString(CultureInfo.InvariantCulture);
            }

            if (h.FsDeviceAttr != null)
            {
                ev.Bindings = Bindings.Match(h.FsDeviceAttr, ev.FsInput);
                if (ev.FsInputAlt.Length > 0) ev.BindingsAlt = Bindings.Match(h.FsDeviceAttr, ev.FsInputAlt);
            }
            else
            {
                ev.Note = "device not present in inputBinding.xml";
            }
            return ev;
        }

        private static string MapVk(int vk, bool extended)
        {
            if (vk >= 0x41 && vk <= 0x5A) return "KEY_" + ((char)vk).ToString().ToLowerInvariant();
            if (vk >= 0x30 && vk <= 0x39) return "KEY_" + ((char)vk);
            if (vk >= 0x70 && vk <= 0x87) return "KEY_f" + (vk - 0x70 + 1);
            if (vk >= 0x60 && vk <= 0x69) return "KEY_KP_" + (vk - 0x60);

            switch (vk)
            {
                case 0x08: return "KEY_backspace";
                case 0x09: return "KEY_tab";
                case 0x0C: return "KEY_KP_5";
                case 0x0D: return extended ? "KEY_KP_enter" : "KEY_return";
                case 0x13: return "KEY_pause";
                case 0x14: return "KEY_capslock";
                case 0x1B: return "KEY_esc";
                case 0x20: return "KEY_space";
                case 0x21: return extended ? "KEY_pageup" : "KEY_KP_9";
                case 0x22: return extended ? "KEY_pagedown" : "KEY_KP_3";
                case 0x23: return extended ? "KEY_end" : "KEY_KP_1";
                case 0x24: return extended ? "KEY_home" : "KEY_KP_7";
                case 0x25: return extended ? "KEY_left" : "KEY_KP_4";
                case 0x26: return extended ? "KEY_up" : "KEY_KP_8";
                case 0x27: return extended ? "KEY_right" : "KEY_KP_6";
                case 0x28: return extended ? "KEY_down" : "KEY_KP_2";
                case 0x2C: return "KEY_print";
                case 0x2D: return extended ? "KEY_insert" : "KEY_KP_0";
                case 0x2E: return extended ? "KEY_delete" : "KEY_KP_period";
                case 0x5B: return "KEY_lwin";
                case 0x5C: return "KEY_rwin";
                case 0x5D: return "KEY_apps";
                case 0x6A: return "KEY_KP_multiply";
                case 0x6B: return "KEY_KP_plus";
                case 0x6D: return "KEY_KP_minus";
                case 0x6E: return "KEY_KP_period";
                case 0x6F: return "KEY_KP_divide";
                case 0x90: return "KEY_numlock";
                case 0x91: return "KEY_scroll";
                case 0xA0: return "KEY_lshift";
                case 0xA1: return "KEY_rshift";
                case 0xA2: return "KEY_lctrl";
                case 0xA3: return "KEY_rctrl";
                case 0xA4: return "KEY_lalt";
                case 0xA5: return "KEY_ralt";
                case 0xBA: return "KEY_semicolon";
                case 0xBB: return "KEY_equals";
                case 0xBC: return "KEY_comma";
                case 0xBD: return "KEY_minus";
                case 0xBE: return "KEY_period";
                case 0xBF: return "KEY_slash";
                case 0xC0: return "KEY_grave";
                case 0xDB: return "KEY_leftbracket";
                case 0xDC: return "KEY_backslash";
                case 0xDD: return "KEY_rightbracket";
                case 0xDE: return "KEY_quote";
            }

            return "VK_0x" + vk.ToString("X2");
        }

        private static void Emit(WatchEvent ev, bool countAsPress)
        {
            if (IsIgnored(ev)) return;

            string stateKey = ev.Source + "|" + ev.DeviceAttr + "|" + ev.FsInput;
            if (ev.Kind == "held")
            {
                if (Stuck.Add(stateKey))
                {
                    StuckDescriptions.Add(DescribeHeld(ev));
                }
            }
            else if (ev.Kind == "release")
            {
                if (Stuck.Remove(stateKey))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("[note] " + DescribeHeld(ev) + " was released; it is tracked normally from now on.");
                    Console.ResetColor();
                }
            }
            else if (Stuck.Contains(stateKey))
            {
                return; // input is still held since startup; ignore its activity
            }

            if (ev.Source != "hat" && (ev.Kind == "press" || ev.Kind == "held"))
            {
                string device = ev.DeviceAttr ?? "";
                HashSet<string> down;
                bool haveDown = DownByDevice.TryGetValue(device, out down);

                foreach (BindingEntry candidate in Bindings.MatchChordCandidates(device, ev.FsInput))
                {
                    if (!InputsWithinRange(candidate.Input, ev.MaxButton)) continue;

                    List<string> tokens = BindingStore.Tokenize(candidate.Input);
                    List<string> missing = new List<string>();
                    foreach (string token in tokens)
                    {
                        if (string.Equals(token, ev.FsInput, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!haveDown || !down.Contains(token)) missing.Add(token);
                    }

                    if (missing.Count == 0)
                    {
                        ev.Chords.Add(candidate);
                    }
                    else
                    {
                        ChordHint hint = new ChordHint();
                        hint.Binding = candidate;
                        hint.Missing = missing;
                        ev.ChordCandidates.Add(hint);
                    }
                }

                ev.Bindings = ev.Bindings.FindAll(delegate(BindingEntry b) { return !b.Chord && InputsWithinRange(b.Input, ev.MaxButton); });
                ev.BindingsAlt = ev.BindingsAlt.FindAll(delegate(BindingEntry b) { return !b.Chord && InputsWithinRange(b.Input, ev.MaxButton); });

                ev.ChordCandidates.Sort(delegate(ChordHint a, ChordHint b)
                {
                    int byCount = a.Missing.Count.CompareTo(b.Missing.Count);
                    if (byCount != 0) return byCount;
                    return string.Compare(a.Binding.Action, b.Binding.Action, StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (ev.Kind == "release")
            {
                ev.Bindings = ev.Bindings.FindAll(delegate(BindingEntry b) { return !b.Chord && InputsWithinRange(b.Input, ev.MaxButton); });
                ev.BindingsAlt = ev.BindingsAlt.FindAll(delegate(BindingEntry b) { return !b.Chord && InputsWithinRange(b.Input, ev.MaxButton); });
            }

            if (ev.Kind != "release")
            {
                string dedupeKey = ev.Source + "|" + ev.DeviceAttr + "|" + ev.FsInput;
                DateTime last;
                if (LastEmit.TryGetValue(dedupeKey, out last) &&
                    (DateTime.UtcNow - last).TotalMilliseconds < 120) return;
                LastEmit[dedupeKey] = DateTime.UtcNow;
            }

            string json;
            string line;
            BuildOutput(ev, out json, out line);

            _eventsEmitted++;

            lock (WriteLock)
            {
                try
                {
                    RotateEventsFileIfNeeded();
                    File.AppendAllText(EventsFile, json + "\r\n", Encoding.UTF8);
                    File.WriteAllText(LastFile, PrettyLast(ev), Encoding.UTF8);
                    File.WriteAllText(LastTxtFile, line, Encoding.UTF8);
                    WriteState();
                }
                catch (Exception ex)
                {
                    // A locked or full log file must never take the watcher down.
                    ReportProblem("log write", ex);
                }
            }

            if (ev.Kind != "release")
            {
                foreach (Seg s in _segments)
                {
                    Console.ForegroundColor = s.C;
                    Console.Write(s.T);
                }
                Console.ResetColor();
                Console.WriteLine();
                Console.WriteLine();
            }
        }

        private static string DescribeHeld(WatchEvent ev)
        {
            string s = ev.DeviceName;
            if (ev.Label.Length > 0) s += " " + ev.Label;
            s += "  " + ev.FsInput;
            if (ev.FsInputAlt.Length > 0) s += " / " + ev.FsInputAlt;
            return s;
        }

        private static void BuildOutput(WatchEvent ev, out string json, out string line)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ts\":\"").Append(DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fff")).Append("\"");
            sb.Append(",\"kind\":\"").Append(ev.Kind).Append("\"");
            sb.Append(",\"source\":\"").Append(ev.Source).Append("\"");
            sb.Append(",\"device\":\"").Append(J(ev.DeviceName)).Append("\"");
            sb.Append(",\"fsDevice\":\"").Append(J(ev.DeviceAttr)).Append("\"");
            if (ev.Vid.Length > 0) sb.Append(",\"vid\":\"").Append(ev.Vid).Append("\"");
            if (ev.Pid.Length > 0) sb.Append(",\"pid\":\"").Append(ev.Pid).Append("\"");
            if (ev.Version.Length > 0) sb.Append(",\"version\":\"").Append(ev.Version).Append("\"");
            if (ev.Category.Length > 0) sb.Append(",\"category\":\"").Append(J(ev.Category)).Append("\"");
            if (ev.Physical >= 0) sb.Append(",\"physical\":").Append(ev.Physical);
            if (ev.Logical >= 0) sb.Append(",\"logical\":").Append(ev.Logical);
            if (ev.Usage >= 0) sb.Append(",\"usage\":").Append(ev.Usage);
            if (ev.Label.Length > 0) sb.Append(",\"label\":\"").Append(J(ev.Label)).Append("\"");
            sb.Append(",\"fsInput\":\"").Append(J(ev.FsInput)).Append("\"");
            if (ev.FsInputAlt.Length > 0) sb.Append(",\"fsInputAlt\":\"").Append(J(ev.FsInputAlt)).Append("\"");
            sb.Append(",\"bindings\":").Append(BindingsJson(ev.Bindings));
            if (ev.Chords.Count > 0) sb.Append(",\"chords\":").Append(ChordsJson(ev.Chords));
            if (ev.ChordCandidates.Count > 0) sb.Append(",\"chordCandidates\":").Append(ChordHintsJson(ev.ChordCandidates));
            if (ev.FsInputAlt.Length > 0) sb.Append(",\"bindingsAlt\":").Append(BindingsJson(ev.BindingsAlt));
            if (ev.Note.Length > 0) sb.Append(",\"note\":\"").Append(J(ev.Note)).Append("\"");
            sb.Append("}");
            json = sb.ToString();

            List<Seg> segs = new List<Seg>();
            Add(segs, DateTime.Now.ToString("HH:mm:ss") + "  ", ConsoleColor.DarkGray);

            if (ev.Source == "keyboard")
            {
                Add(segs, "KEYBOARD   ", ConsoleColor.Cyan);
                Add(segs, DisplayKey(ev.FsInput), ConsoleColor.White);
                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, Pad(ev.FsInput, 12) + " ->  ", ConsoleColor.Gray);
                AddBindings(segs, ev.Bindings, 4);
            }
            else if (ev.Source == "mouse")
            {
                Add(segs, "MOUSE      ", ConsoleColor.Cyan);
                Add(segs, DisplayMouse(ev.FsInput), ConsoleColor.White);
                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, Pad(ev.FsInput, 24) + " ->  ", ConsoleColor.Gray);
                AddBindings(segs, ev.Bindings, 4);
            }
            else if (ev.Source == "hat")
            {
                Add(segs, ev.DeviceName, ConsoleColor.Cyan);
                Add(segs, "   ", ConsoleColor.DarkGray);
                Add(segs, ev.Label, ConsoleColor.Magenta);
                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, Pad(ev.FsInput, 22) + " ->  ", ConsoleColor.Gray);
                AddBindings(segs, ev.Bindings, 4);
            }
            else
            {
                Add(segs, ev.DeviceName, ConsoleColor.Cyan);
                Add(segs, "   ", ConsoleColor.DarkGray);
                Add(segs, DisplayButton(ev), ev.Kind == "held" ? ConsoleColor.Yellow : ConsoleColor.White);
                Add(segs, ev.HasMapping ? "  (physical " + ev.Physical + ")" : "  (HID index " + ev.Physical + ")", ConsoleColor.DarkGray);
                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, Pad(ev.FsInput, 12) + " ->  ", ConsoleColor.Gray);
                AddBindings(segs, ev.Bindings, 4);
            }

            if (ev.Kind == "held")
            {
                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, "[already down when the watcher started]", ConsoleColor.Yellow);
            }
            if (ev.Chords.Count > 0)
            {
                foreach (BindingEntry c in ev.Chords)
                {
                    Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                    Add(segs, "chord ", ConsoleColor.Yellow);
                    Add(segs, Pad(ChordLabel(c), 24) + " ->  ", ConsoleColor.Gray);
                    Add(segs, c.Action, ConsoleColor.Green);
                }
            }
            int shownCandidates = 0;
            foreach (ChordHint hint in ev.ChordCandidates)
            {
                if (shownCandidates >= 10)
                {
                    Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                    Add(segs, "chord? +" + (ev.ChordCandidates.Count - shownCandidates) + " more", ConsoleColor.DarkYellow);
                    break;
                }
                shownCandidates++;

                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, "chord? ", ConsoleColor.DarkYellow);
                Add(segs, Pad("needs " + string.Join(" + ", hint.Missing.ToArray()), 24) + " ->  ", ConsoleColor.Gray);
                Add(segs, hint.Binding.Action, ConsoleColor.Green);
            }
            if (ev.Note.Length > 0)
            {
                Add(segs, Environment.NewLine + "           ", ConsoleColor.DarkGray);
                Add(segs, "[" + ev.Note + "]", ConsoleColor.Yellow);
            }

            _segments = segs;
            line = string.Concat(segs.ConvertAll(s => s.T).ToArray());
        }

        private static List<Seg> _segments;

        private sealed class Seg
        {
            public string T;
            public ConsoleColor C;
            public Seg(string text, ConsoleColor color) { T = text; C = color; }
        }

        private static void Add(List<Seg> segs, string text, ConsoleColor color)
        {
            segs.Add(new Seg(text, color));
        }

        private static void AddBindings(List<Seg> segs, List<BindingEntry> list, int max)
        {
            if (list == null || list.Count == 0)
            {
                Add(segs, "(nothing bound)", ConsoleColor.DarkGray);
                return;
            }

            List<string> names = new List<string>();
            foreach (BindingEntry e in list)
            {
                string n = e.Action + (e.Chord ? " (chord)" : "");
                if (!names.Contains(n)) names.Add(n);
            }

            for (int i = 0; i < names.Count && i < max; i++)
            {
                if (i > 0) Add(segs, ", ", ConsoleColor.DarkGray);
                Add(segs, names[i], ConsoleColor.Green);
            }
            if (names.Count > max) Add(segs, ", +" + (names.Count - max) + " more", ConsoleColor.DarkGray);
        }

        private static string ChordLabel(BindingEntry e)
        {
            List<string> tokens = BindingStore.Tokenize(e.Input);
            return string.Join(" + ", tokens.ToArray());
        }

        private static string ChordsJson(List<BindingEntry> list)
        {
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{\"inputs\":\"").Append(J(list[i].Input)).Append("\"");
                sb.Append(",\"action\":\"").Append(J(list[i].Action)).Append("\"");
                sb.Append(",\"index\":").Append(list[i].Index).Append("}");
            }
            sb.Append("]");
            return sb.ToString();
        }

        private static string ChordHintsJson(List<ChordHint> list)
        {
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{\"inputs\":\"").Append(J(list[i].Binding.Input)).Append("\"");
                sb.Append(",\"missing\":[");
                for (int k = 0; k < list[i].Missing.Count; k++)
                {
                    if (k > 0) sb.Append(",");
                    sb.Append("\"").Append(J(list[i].Missing[k])).Append("\"");
                }
                sb.Append("],\"action\":\"").Append(J(list[i].Binding.Action)).Append("\"");
                sb.Append(",\"index\":").Append(list[i].Binding.Index).Append("}");
            }
            sb.Append("]");
            return sb.ToString();
        }

        private static string DisplayKey(string fsInput)
        {
            string s = fsInput.StartsWith("KEY_") ? fsInput.Substring(4) : fsInput;
            if (s.Length == 1) return s.ToUpperInvariant();
            switch (s)
            {
                case "esc": return "Esc";
                case "return": return "Enter";
                case "space": return "Space";
                case "backspace": return "Backspace";
                case "lshift": return "Left Shift";
                case "rshift": return "Right Shift";
                case "lctrl": return "Left Ctrl";
                case "rctrl": return "Right Ctrl";
                case "lalt": return "Left Alt";
                case "ralt": return "Right Alt";
                case "pageup": return "Page Up";
                case "pagedown": return "Page Down";
                case "insert": return "Insert";
                case "delete": return "Delete";
                case "home": return "Home";
                case "end": return "End";
                case "left": return "Left Arrow";
                case "right": return "Right Arrow";
                case "up": return "Up Arrow";
                case "down": return "Down Arrow";
            }
            if (s.StartsWith("KP_")) return "Numpad " + s.Substring(3);
            if (s.StartsWith("f") && s.Length <= 3) return s.ToUpperInvariant();
            return s;
        }

        private static string DisplayMouse(string fsInput)
        {
            switch (fsInput)
            {
                case "MOUSE_BUTTON_LEFT": return "Left click";
                case "MOUSE_BUTTON_RIGHT": return "Right click";
                case "MOUSE_BUTTON_MIDDLE": return "Middle click";
                case "MOUSE_BUTTON_WHEEL_UP": return "Wheel up";
                case "MOUSE_BUTTON_WHEEL_DOWN": return "Wheel down";
                case "MOUSE_ALT_COMMAND_BUTTON": return "Side button 1";
                case "MOUSE_ALT_COMMAND2_BUTTON": return "Side button 2";
            }
            return fsInput;
        }

        private static string DisplayButton(WatchEvent ev)
        {
            if (ev.Label.Length > 0) return ev.Label;
            if (ev.FsInput.StartsWith("BUTTON_", StringComparison.OrdinalIgnoreCase))
                return "button " + ev.FsInput.Substring(7);
            return "button " + ev.Physical;
        }

        private static bool SameBindings(List<BindingEntry> a, List<BindingEntry> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Action != b[i].Action) return false;
            }
            return true;
        }

        private static string FormatBindingList(List<BindingEntry> list, int max)
        {
            if (list == null || list.Count == 0) return "(unbound)";
            List<string> names = new List<string>();
            foreach (BindingEntry e in list)
            {
                string n = e.Action + (e.Chord ? " (chord)" : "") + " [" + e.Index + "]";
                if (!names.Contains(n)) names.Add(n);
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < names.Count && i < max; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(names[i]);
            }
            if (names.Count > max) sb.Append(", +").Append(names.Count - max).Append(" more");
            return sb.ToString();
        }

        private static string BindingsJson(List<BindingEntry> list)
        {
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{\"action\":\"").Append(J(list[i].Action)).Append("\"");
                sb.Append(",\"index\":").Append(list[i].Index);
                sb.Append(",\"chord\":").Append(list[i].Chord ? "true" : "false");
                sb.Append(",\"raw\":\"").Append(J(list[i].Input)).Append("\"}");
            }
            sb.Append("]");
            return sb.ToString();
        }

        private static string PrettyLast(WatchEvent ev)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ts\":\"").Append(DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fff")).Append("\"");
            sb.Append(",\"kind\":\"").Append(ev.Kind).Append("\"");
            sb.Append(",\"device\":\"").Append(J(ev.DeviceName)).Append("\"");
            sb.Append(",\"fsDevice\":\"").Append(J(ev.DeviceAttr)).Append("\"");
            if (ev.Label.Length > 0) sb.Append(",\"label\":\"").Append(J(ev.Label)).Append("\"");
            if (ev.Physical >= 0) sb.Append(",\"physical\":").Append(ev.Physical);
            if (ev.Logical >= 0) sb.Append(",\"logical\":").Append(ev.Logical);
            sb.Append(",\"fsInput\":\"").Append(J(ev.FsInput)).Append("\"");
            if (ev.FsInputAlt.Length > 0) sb.Append(",\"fsInputAlt\":\"").Append(J(ev.FsInputAlt)).Append("\"");
            sb.Append(",\"bindings\":").Append(BindingsJson(ev.Bindings));
            if (ev.Chords.Count > 0) sb.Append(",\"chords\":").Append(ChordsJson(ev.Chords));
            if (ev.ChordCandidates.Count > 0) sb.Append(",\"chordCandidates\":").Append(ChordHintsJson(ev.ChordCandidates));
            if (ev.FsInputAlt.Length > 0) sb.Append(",\"bindingsAlt\":").Append(BindingsJson(ev.BindingsAlt));
            sb.Append(",\"human\":\"").Append(J(ev.Kind + " " + (ev.Label.Length > 0 ? ev.Label + " " : "") + ev.FsInput)).Append("\"");
            sb.Append("}");
            return sb.ToString();
        }

        private static void WriteState()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ts\":\"").Append(DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fff")).Append("\"");
            sb.Append(",\"held\":[");
            bool first = true;
            foreach (int vk in KbDown)
            {
                if (!first) sb.Append(",");
                first = false;
                sb.Append("{\"device\":\"keyboard\",\"fsInput\":\"").Append(J(MapVk(vk, true))).Append("\"");
                sb.Append(",\"stuck\":").Append(Stuck.Contains("keyboard|KB_MOUSE_DEFAULT|" + MapVk(vk, true)) ? "true" : "false").Append("}");
            }
            foreach (HidInfo h in HidDevices)
            {
                foreach (int usage in h.Down)
                {
                    WatchEvent ev = BuildHidEvent(h, usage, usage - 1, "state");
                    if (ev == null) continue;
                    if (IsIgnored(ev)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append("{\"device\":\"").Append(J(h.DisplayName)).Append("\"");
                    sb.Append(",\"fsDevice\":\"").Append(J(h.FsDeviceAttr)).Append("\"");
                    if (ev.Label.Length > 0) sb.Append(",\"label\":\"").Append(J(ev.Label)).Append("\"");
                    sb.Append(",\"physical\":").Append(ev.Physical);
                    sb.Append(",\"fsInput\":\"").Append(J(ev.FsInput)).Append("\"");
                    sb.Append(",\"stuck\":").Append(Stuck.Contains("hid|" + h.FsDeviceAttr + "|" + ev.FsInput) ? "true" : "false").Append("}");
                }
            }
            sb.Append("]}");
            File.WriteAllText(StateFile, sb.ToString(), Encoding.UTF8);
        }

        private static void PrintLayout()
        {
            foreach (HidInfo h in HidDevices)
            {
                if (h.Map == null || h.FsDeviceAttr == null) continue;

                Console.WriteLine(h.DisplayName + "   (" + h.Map.FileName + ")");
                List<ButtonInfo> buttons = new List<ButtonInfo>(h.Map.Buttons.Values);
                buttons.Sort(delegate(ButtonInfo a, ButtonInfo b) { return a.Logical.CompareTo(b.Logical); });

                foreach (ButtonInfo b in buttons)
                {
                    string fs = "BUTTON_" + (b.Logical + 1).ToString(CultureInfo.InvariantCulture);
                    List<BindingEntry> binds = Bindings.Match(h.FsDeviceAttr, fs);
                    string actions = binds.Count == 0 ? "(unbound)" : FormatBindingList(binds, 4);
                    Console.WriteLine("  " + Pad(b.Label, 8) + " " + Pad(fs, 12) + " ->  " + actions);
                }
                Console.WriteLine();
            }
        }

        private static void Dump()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"bindingsFile\":\"").Append(J(_bindingsPath)).Append("\"");
            sb.Append(",\"actions\":").Append(Bindings.Entries.Count);
            sb.Append(",\"devices\":[");
            for (int i = 0; i < Bindings.Devices.Count; i++)
            {
                if (i > 0) sb.Append(",");
                string dev = Bindings.Devices[i];
                string path;
                Bindings.DevicePaths.TryGetValue(dev, out path);
                sb.Append("{\"attr\":\"").Append(J(dev)).Append("\"");
                if (!string.IsNullOrEmpty(path)) sb.Append(",\"path\":\"").Append(J(path)).Append("\"");
                sb.Append("}");
            }
            sb.Append("],\"hid\":[");
            for (int i = 0; i < HidDevices.Count; i++)
            {
                HidInfo h = HidDevices[i];
                if (i > 0) sb.Append(",");
                sb.Append("{\"name\":\"").Append(J(h.DisplayName)).Append("\"");
                sb.Append(",\"vid\":\"").Append(h.Vid.ToString("X4")).Append("\"");
                sb.Append(",\"pid\":\"").Append(h.Pid.ToString("X4")).Append("\"");
                sb.Append(",\"version\":\"").Append(h.Version.ToString("X4")).Append("\"");
                sb.Append(",\"buttons\":").Append(h.MaxButtons);
                sb.Append(",\"map\":\"").Append(J(h.Map != null ? h.Map.FileName : "")).Append("\"");
                sb.Append(",\"fsDevice\":\"").Append(J(h.FsDeviceAttr)).Append("\"");
                sb.Append(",\"path\":\"").Append(J(h.Path)).Append("\"}");
            }
            sb.Append("]}");
            Console.WriteLine(sb.ToString());
        }

        private static string J(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("X4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private static string Pad(string s, int width)
        {
            if (s == null) s = "";
            if (s.Length >= width) return s;
            return s.PadRight(width);
        }

        private static void WriteDiagnostics()
        {
            try
            {
                using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess())
                {
                    p.Refresh();
                    string line = string.Format(
                        "{0:yyyy-MM-dd HH:mm:ss}  events={1}  workingSet={2} MB  private={3} MB  handles={4}  threads={5}{6}",
                        DateTime.Now, _eventsEmitted,
                        p.WorkingSet64 / (1024 * 1024),
                        p.PrivateMemorySize64 / (1024 * 1024),
                        p.HandleCount, p.Threads.Count, Environment.NewLine);

                    File.AppendAllText(Path.Combine(_outDir, "diag.log"), line, Encoding.UTF8);
                }
            }
            catch
            {
            }
        }

        private static void LogCrash(string where, Exception ex)
        {
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + where + Environment.NewLine +
                              (ex != null ? ex.ToString() : "(no exception object)") +
                              Environment.NewLine + Environment.NewLine;
                File.AppendAllText(Path.Combine(_outDir, "crash.log"), line, Encoding.UTF8);
                Console.Error.WriteLine("[keywatch] " + where + ": " + (ex != null ? ex.Message : "unknown error"));
            }
            catch { }
        }

        private static void ReportProblem(string where, Exception ex)
        {
            try
            {
                lock (ProblemLogTimes)
                {
                    DateTime last;
                    if (ProblemLogTimes.TryGetValue(where, out last) && (DateTime.UtcNow - last).TotalSeconds < 10) return;
                    ProblemLogTimes[where] = DateTime.UtcNow;
                }

                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + where + ": " +
                              (ex != null ? ex.ToString() : "unknown error") + Environment.NewLine;
                File.AppendAllText(Path.Combine(_outDir, "problems.log"), line, Encoding.UTF8);
                Console.Error.WriteLine("[keywatch] " + where + ": " + (ex != null ? ex.Message : "unknown error"));
            }
            catch { }
        }
    }

    internal sealed class HiddenForm : Form
    {
        public HiddenForm()
        {
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = new System.Drawing.Point(-32000, -32000);
            Size = new System.Drawing.Size(1, 1);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Program.OnHandleReady(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_INPUT)
            {
                Program.OnRawInput(m.LParam);
            }
            base.WndProc(ref m);
        }
    }
}
