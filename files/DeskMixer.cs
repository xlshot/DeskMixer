// Desk Mixer: volume, microphone and stream scene control from a web page.
// Setup compiles this file on your PC with the C# compiler that ships with Windows,
// so it sticks to C# 5 syntax and needs nothing else installed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Desk Mixer")]
[assembly: AssemblyProduct("Desk Mixer")]
[assembly: AssemblyCompany("xlshot")]
[assembly: AssemblyDescription("Desk Mixer, https://mixer.xlshot.com")]
[assembly: AssemblyVersion("1.9.0.0")]

namespace DeskMixer
{
    // ---------------------------------------------------------------- Windows audio interfaces
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct PropertyKey { public Guid Id; public int Pid; }

    [StructLayout(LayoutKind.Explicit)]
    struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Value;
        [FieldOffset(16)] public IntPtr Extra;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out int count);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(int ch, float db, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(int ch, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(int ch, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(int ch, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr id, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr id, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr ctx);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr ctx);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(ref Guid group, IntPtr ctx);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out int pid);
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    // Not documented by Microsoft, but it is what every sound switcher uses to change the default device.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class PolicyConfigClass { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
        [PreserveSig] int GetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int ResetDeviceFormat(IntPtr a);
        [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetProcessingPeriod(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
        [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    static class Native
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr LoadLibrary(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PropVariant v);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] public static extern bool Process32First(IntPtr h, ref ProcessEntry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] public static extern bool Process32Next(IntPtr h, ref ProcessEntry e);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ProcessEntry
        {
            public int Size; public int Usage; public int Pid; public IntPtr Heap; public int Module;
            public int Threads; public int ParentPid; public int Priority; public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe;
        }

        public static string PathOf(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid); // query limited information
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        public static Dictionary<int, ProcessEntry> Processes()
        {
            var map = new Dictionary<int, ProcessEntry>();
            IntPtr snap = CreateToolhelp32Snapshot(2, 0);
            if (snap == new IntPtr(-1)) return map;
            try
            {
                var e = new ProcessEntry();
                e.Size = Marshal.SizeOf(typeof(ProcessEntry));
                if (Process32First(snap, ref e))
                    do { map[e.Pid] = e; } while (Process32Next(snap, ref e));
            }
            finally { CloseHandle(snap); }
            return map;
        }
    }

    // ---------------------------------------------------------------- state shared with the web page
    static class Hub
    {
        public static readonly object Sync = new object();
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
        static object audio = new Dictionary<string, object> { { "ready", false } };
        static object streamlabs = new Dictionary<string, object> { { "status", "off" } };
        static object discord = new Dictionary<string, object> { { "status", "setup" } };
        public static string State = "{}", Meters = "{}";
        public static int StateVersion, MeterVersion, Clients;

        public static void SetAudio(object value) { lock (Sync) { audio = value; Rebuild(); } }
        public static void SetStreamlabs(object value) { lock (Sync) { streamlabs = value; Rebuild(); } }

        static object update = new Dictionary<string, object> { { "current", Update.Current }, { "status", "none" } };
        public static void SetUpdate(object value) { lock (Sync) { update = value; Rebuild(); } }

        static object chat = new Dictionary<string, object> { { "status", "setup" } };
        public static int ChatVersion;
        public static void SetChat(object value) { lock (Sync) { chat = value; Rebuild(); } }

        static object overlay = new Dictionary<string, object> { { "on", false } };
        public static void SetOverlay(object value) { lock (Sync) { overlay = value; Rebuild(); } }

        static object music = new Dictionary<string, object> { { "status", "off" } };
        public static void SetMusic(object value) { lock (Sync) { music = value; Rebuild(); } }

        public static void SetDiscord(object value) { lock (Sync) { discord = value; Rebuild(); } }

        static void Rebuild()
        {
            string next = Json.Serialize(new Dictionary<string, object> { { "audio", audio }, { "streamlabs", streamlabs }, { "discord", discord }, { "music", music }, { "chat", chat }, { "overlay", overlay }, { "update", update } });
            if (next == State) return;
            State = next; StateVersion++;
            Monitor.PulseAll(Sync);
        }

        public static void SetMeters(string json)
        {
            lock (Sync)
            {
                if (json == Meters) return;
                Meters = json; MeterVersion++;
                Monitor.PulseAll(Sync);
            }
        }
    }

    // ---------------------------------------------------------------- volume control (one dedicated thread owns all audio objects)
    class Endpoint
    {
        public string Id, Name; public bool IsDefault, IsMic;
        public IAudioEndpointVolume Volume; public IAudioMeterInformation Meter;
    }

    class AppInfo { public string Id, Name, Path, Exe; }

    class Session { public AppInfo App; public ISimpleAudioVolume Volume; public IAudioMeterInformation Meter; }

    static class AudioEngine
    {
        class Command { public string Kind, Id; public float? Volume; public bool? Mute; }

        static readonly Queue<Command> queue = new Queue<Command>();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly List<object> owned = new List<object>();
        static readonly List<Endpoint> endpoints = new List<Endpoint>();
        static readonly List<Session> sessions = new List<Session>();
        static readonly Dictionary<string, AppInfo> appsByPath = new Dictionary<string, AppInfo>();
        static readonly Dictionary<int, KeyValuePair<string, AppInfo>> appsByPid = new Dictionary<int, KeyValuePair<string, AppInfo>>();
        static readonly Dictionary<string, AppInfo> appsById = new Dictionary<string, AppInfo>();
        static Guid context = new Guid("6d1b7a52-3b8e-4c57-9f0a-7f1f7ad0e6b1");
        static IMMDeviceEnumerator enumerator;
        static volatile bool reset;
        static volatile int beat;

        public static volatile string Quiet = ""; // apps that can't be heard because they are muted or at 0
        public static void Reset() { reset = true; wake.Set(); }
        public static bool Stuck { get { int clients; lock (Hub.Sync) clients = Hub.Clients; return clients > 0 && Environment.TickCount - beat > 8000; } }

        public static void Start()
        {
            var t = new Thread(Loop) { IsBackground = true, Name = "audio" };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        public static void Set(string kind, string id, float? volume, bool? mute)
        {
            lock (queue) queue.Enqueue(new Command { Kind = kind, Id = id, Volume = volume, Mute = mute });
            wake.Set();
        }

        public static void Wake() { wake.Set(); }

        public static string PathForIcon(string id)
        {
            lock (appsById) { AppInfo a; return appsById.TryGetValue(id, out a) ? a.Path : null; }
        }

        static void Loop()
        {
            var clock = Stopwatch.StartNew();
            long nextScan = 0;
            while (true)
            {
                beat = Environment.TickCount;
                bool idle;
                lock (Hub.Sync) idle = Hub.Clients == 0;
                lock (queue) idle = idle && queue.Count == 0;
                if (idle) { Release(); nextScan = 0; wake.WaitOne(); continue; }
                try
                {
                    if (reset) { reset = false; enumerator = null; nextScan = 0; }
                    if (clock.ElapsedMilliseconds >= nextScan) { Scan(); nextScan = clock.ElapsedMilliseconds + 1000; }
                    while (true)
                    {
                        Command c;
                        lock (queue) { if (queue.Count == 0) break; c = queue.Dequeue(); }
                        Apply(c);
                    }
                    Publish();
                }
                catch (Exception e) { Program.Log("audio", e); enumerator = null; nextScan = clock.ElapsedMilliseconds + 1000; }
                wake.WaitOne(66);
            }
        }

        static T Own<T>(T o) where T : class { if (o != null) owned.Add(o); return o; }

        static void Release()
        {
            endpoints.Clear(); sessions.Clear();
            foreach (object o in owned)
                try { Marshal.FinalReleaseComObject(o); } catch { }
            owned.Clear();
        }

        static object Activate(IMMDevice device, Type type)
        {
            Guid iid = type.GUID; object o;
            return device.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? Own(o) : null;
        }

        static void Scan()
        {
            Release();
            if (enumerator == null) enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
            var processes = Native.Processes();
            for (int flow = 0; flow < 2; flow++)
            {
                string defaultId = null; IMMDevice d;
                if (enumerator.GetDefaultAudioEndpoint(flow, 0, out d) == 0 && d != null) { Own(d); d.GetId(out defaultId); }
                IMMDeviceCollection list; int count;
                if (enumerator.EnumAudioEndpoints(flow, 1, out list) != 0 || list == null) continue; // active devices only
                Own(list); list.GetCount(out count);
                for (int i = 0; i < count; i++)
                    try
                    {
                        IMMDevice device;
                        if (list.Item(i, out device) != 0 || device == null) continue;
                        Own(device);
                        string id; device.GetId(out id);
                        var ep = new Endpoint { Id = id, IsMic = flow == 1, IsDefault = id == defaultId, Name = NameOf(device) };
                        ep.Volume = Activate(device, typeof(IAudioEndpointVolume)) as IAudioEndpointVolume;
                        ep.Meter = Activate(device, typeof(IAudioMeterInformation)) as IAudioMeterInformation;
                        if (ep.Volume != null) endpoints.Add(ep);
                        if (flow == 0) ScanSessions(device, processes);
                    }
                    catch (Exception e) { Program.Log("device", e); }
            }
        }

        static void ScanSessions(IMMDevice device, Dictionary<int, Native.ProcessEntry> processes)
        {
            var manager = Activate(device, typeof(IAudioSessionManager2)) as IAudioSessionManager2;
            IAudioSessionEnumerator list; int count;
            if (manager == null || manager.GetSessionEnumerator(out list) != 0 || list == null) return;
            Own(list); list.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                object raw;
                if (list.GetSession(i, out raw) != 0 || raw == null) continue;
                Own(raw);
                var control = raw as IAudioSessionControl2;
                var volume = raw as ISimpleAudioVolume;
                if (control == null || volume == null) continue;
                int state, pid;
                if (control.GetState(out state) != 0 || state == 2) continue; // expired
                control.GetProcessId(out pid);
                bool system = control.IsSystemSoundsSession() == 0 || pid == 0;
                if (!system && !processes.ContainsKey(pid)) continue;
                sessions.Add(new Session { App = system ? SystemSounds : Identify(pid, processes), Volume = volume, Meter = raw as IAudioMeterInformation });
            }
        }

        static readonly AppInfo SystemSounds = new AppInfo { Id = "system", Name = "System sounds" };

        static AppInfo Identify(int pid, Dictionary<int, Native.ProcessEntry> processes)
        {
            string exe = processes[pid].Exe;
            KeyValuePair<string, AppInfo> known;
            if (appsByPid.TryGetValue(pid, out known) && known.Key == exe) return known.Value;

            // Apps built on Edge WebView2 (Teams and others) play sound from a helper process: credit the app itself.
            int owner = pid;
            for (int hops = 0; hops < 6 && processes.ContainsKey(owner) &&
                 processes[owner].Exe.Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase); hops++)
                owner = processes[owner].ParentPid;
            if (!processes.ContainsKey(owner)) owner = pid;

            string path = Native.PathOf(owner);
            string key = (path ?? processes[owner].Exe).ToLowerInvariant();
            AppInfo app;
            if (!appsByPath.TryGetValue(key, out app))
            {
                app = new AppInfo { Id = Hash(key), Path = path, Name = Describe(path, processes[owner].Exe), Exe = processes[owner].Exe };
                appsByPath[key] = app;
                lock (appsById) appsById[app.Id] = app;
            }
            appsByPid[pid] = new KeyValuePair<string, AppInfo>(exe, app);
            return app;
        }

        static string Describe(string path, string exe)
        {
            string name = null;
            try { if (path != null) name = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch { }
            if (!string.IsNullOrWhiteSpace(name)) return name.Trim();
            name = Path.GetFileNameWithoutExtension(exe);
            return name.Length > 0 ? char.ToUpper(name[0]) + name.Substring(1) : "Unknown app";
        }

        static string Hash(string s)
        {
            using (var md5 = SHA256.Create())
                return "a" + BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(s)), 0, 8).Replace("-", "").ToLowerInvariant();
        }

        public static string NameOf(IMMDevice device)
        {
            IPropertyStore store;
            if (device.OpenPropertyStore(0, out store) != 0 || store == null) return "Audio device";
            var key = new PropertyKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            PropVariant v;
            if (store.GetValue(ref key, out v) != 0) return "Audio device";
            string name = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : null;
            Native.PropVariantClear(ref v);
            Marshal.ReleaseComObject(store);
            return string.IsNullOrEmpty(name) ? "Audio device" : name;
        }

        static void Apply(Command c)
        {
            if (c.Kind == "app")
            {
                foreach (Session s in sessions)
                {
                    if (s.App.Id != c.Id) continue;
                    if (c.Volume.HasValue) s.Volume.SetMasterVolume(c.Volume.Value, ref context);
                    if (c.Mute.HasValue) s.Volume.SetMute(c.Mute.Value, ref context);
                }
                return;
            }
            foreach (Endpoint e in endpoints)
            {
                if (e.Id != c.Id) continue;
                if (c.Volume.HasValue) e.Volume.SetMasterVolumeLevelScalar(c.Volume.Value, ref context);
                if (c.Mute.HasValue) e.Volume.SetMute(c.Mute.Value, ref context);
            }
        }

        static float Peak(IAudioMeterInformation m)
        {
            float p;
            return m != null && m.GetPeakValue(out p) == 0 ? p : 0;
        }

        static Dictionary<string, object> Row(string id, string name, float volume, bool mute)
        {
            return new Dictionary<string, object> {
                { "id", id }, { "name", name }, { "vol", (int)Math.Round(volume * 100) }, { "mute", mute } };
        }

        static void Publish()
        {
            var peaks = new Dictionary<string, float>();
            var outputs = new List<object>(); var mics = new List<object>();
            foreach (Endpoint e in endpoints)
            {
                float v; bool m;
                if (e.Volume.GetMasterVolumeLevelScalar(out v) != 0 || e.Volume.GetMute(out m) != 0) continue;
                var row = Row(e.Id, e.Name, v, m);
                row["def"] = e.IsDefault;
                (e.IsMic ? mics : outputs).Add(row);
                peaks[e.Id] = m ? 0 : Peak(e.Meter);
                if (!m && e.IsMic && e.Name.StartsWith("Voicemeeter Out B1")) peaks[e.Id] = Math.Max(peaks[e.Id], Voicemeeter.MicLevel);
            }

            var apps = new SortedDictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            foreach (Session s in sessions)
            {
                float v; bool m;
                if (s.Volume.GetMasterVolume(out v) != 0 || s.Volume.GetMute(out m) != 0) continue;
                string sort = (s.App == SystemSounds ? "\uffff" : s.App.Name) + "\n" + s.App.Id;
                Dictionary<string, object> row;
                if (!apps.TryGetValue(sort, out row))
                {
                    row = Row(s.App.Id, s.App.Name, v, m);
                    row["icon"] = s.App.Path != null;
                    apps[sort] = row;
                    peaks[s.App.Id] = 0;
                }
                else
                {
                    row["vol"] = Math.Max((int)row["vol"], (int)Math.Round(v * 100));
                    row["mute"] = (bool)row["mute"] && m;
                }
                if (!m) peaks[s.App.Id] = Math.Max(peaks[s.App.Id], Peak(s.Meter));
            }

            var silent = new List<string>();
            foreach (var app in apps.Values) if ((bool)app["mute"] || (int)app["vol"] == 0) silent.Add((string)app["name"]);
            Quiet = string.Join(", ", silent);

            Hub.SetAudio(new Dictionary<string, object> {
                { "ready", true }, { "outputs", outputs }, { "mics", mics }, { "apps", new List<object>(apps.Values) } });

            var programs = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            foreach (Session s in sessions)
            {
                bool m;
                if (s.App.Exe == null || s.Volume.GetMute(out m) != 0 || m) continue;
                float loud; programs.TryGetValue(s.App.Exe, out loud);
                programs[s.App.Exe] = Math.Max(loud, Peak(s.Meter));
            }
            if (Settings.Obs) Obs.AddLevels(peaks);
            else { Streamlabs.AddLevels(peaks, endpoints, programs); MicLink.AddTo(peaks); }

            var levels = new Dictionary<string, int>();
            foreach (var p in peaks) levels[p.Key] = (int)Math.Round(Math.Min(1f, p.Value) * 1000);
            Hub.SetMeters(Hub.Json.Serialize(levels));
        }
    }

    // ---------------------------------------------------------------- Voicemeeter (through its own remote control DLL)
    static class Voicemeeter
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Number(int n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int OutNumber(out int n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)] delegate int GetFloat(string name, out float value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)] delegate int SetFloat(string name, float value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetText([MarshalAs(UnmanagedType.LPStr)] string name, [Out] byte[] value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetText([MarshalAs(UnmanagedType.LPStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Level(int type, int channel, out float value);

        class Job { public Func<object> Work; public object Result; public readonly ManualResetEvent Done = new ManualResetEvent(false); }

        static Plain login, dirty; static Number run; static OutNumber kind; static GetFloat getFloat; static SetFloat setFloat; static GetText getText; static SetText setText; static Level level;
        static readonly Queue<Job> jobs = new Queue<Job>();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static volatile bool installed;
        public static volatile float MicLevel;

        public static bool Installed { get { return installed; } }

        // Its DLL wants every call to come from the same thread.
        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "voicemeeter" }.Start(); }

        static T Bind<T>(IntPtr dll, string name) where T : class
        {
            IntPtr p = Native.GetProcAddress(dll, name);
            if (p == IntPtr.Zero) throw new MissingMethodException(name);
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        static bool Load()
        {
            string uninstall = null;
            foreach (string root in new[] { @"SOFTWARE\WOW6432Node\", @"SOFTWARE\" })
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(root + @"Microsoft\Windows\CurrentVersion\Uninstall\VB:Voicemeeter {17359A74-1236-5467}"))
                    if (uninstall == null && k != null) uninstall = k.GetValue("UninstallString") as string;
            if (uninstall == null) return false;
            string path = Path.Combine(Path.GetDirectoryName(uninstall.Trim('"')), IntPtr.Size == 8 ? "VoicemeeterRemote64.dll" : "VoicemeeterRemote.dll");
            IntPtr dll = File.Exists(path) ? Native.LoadLibrary(path) : IntPtr.Zero;
            if (dll == IntPtr.Zero) return false;
            login = Bind<Plain>(dll, "VBVMR_Login"); dirty = Bind<Plain>(dll, "VBVMR_IsParametersDirty"); run = Bind<Number>(dll, "VBVMR_RunVoicemeeter");
            kind = Bind<OutNumber>(dll, "VBVMR_GetVoicemeeterType"); getFloat = Bind<GetFloat>(dll, "VBVMR_GetParameterFloat"); setFloat = Bind<SetFloat>(dll, "VBVMR_SetParameterFloat");
            getText = Bind<GetText>(dll, "VBVMR_GetParameterStringW"); setText = Bind<SetText>(dll, "VBVMR_SetParameterStringW"); level = Bind<Level>(dll, "VBVMR_GetLevel");
            return login() >= 0;
        }

        static void Loop()
        {
            try { installed = Load(); } catch (Exception e) { Program.Log("voicemeeter", e); }
            while (true)
            {
                int clients; lock (Hub.Sync) clients = Hub.Clients;
                wake.WaitOne(clients > 0 && installed ? 66 : 1000);
                while (true)
                {
                    Job j; lock (jobs) { if (jobs.Count == 0) break; j = jobs.Dequeue(); }
                    try { j.Result = j.Work(); } catch (Exception e) { Program.Log("voicemeeter", e); }
                    j.Done.Set();
                }
                if (!installed || clients == 0) { MicLevel = 0; continue; }
                int type = Kind(); float left = 0, right = 0;
                int first = type == 1 || type == 4 ? 8 : type == 2 || type == 5 ? 24 : 40; // where bus B1 starts in each edition
                if (type > 0) { level(3, first, out left); level(3, first + 1, out right); }
                MicLevel = Math.Max(0, Math.Max(left, right));
            }
        }

        static int Kind() { int t; return installed && kind(out t) == 0 ? t : 0; }

        static object Do(Func<object> work, int wait)
        {
            var j = new Job { Work = work };
            lock (jobs) jobs.Enqueue(j);
            wake.Set();
            return j.Done.WaitOne(wait) ? j.Result : null;
        }

        public static bool Running { get { object o = Do(delegate { return Kind() > 0; }, 3000); return o is bool && (bool)o; } }

        // The speakers or headphones Voicemeeter itself plays through (its A1 output).
        public static string Output
        {
            get
            {
                return Do(delegate
                {
                    if (Kind() == 0) return "";
                    dirty();
                    var text = new byte[1024];
                    return getText("Bus[0].device.name", text) == 0 ? Encoding.Unicode.GetString(text).Split('\0')[0] : "";
                }, 3000) as string ?? "";
            }
        }

        public static bool Muted { get { object o = Do(delegate { float v; dirty(); return Kind() > 0 && getFloat("Bus[0].Mute", out v) == 0 && v > 0; }, 3000); return o is bool && (bool)o; } }
        public static void Unmute() { Do(delegate { return setFloat("Bus[0].Mute", 0); }, 3000); }
        public static bool SetOutput(string name) { object o = Do(delegate { return setText("Bus[0].device.wdm", name) == 0; }, 3000); return o is bool && (bool)o; }
        public static bool Restart() { object o = Do(delegate { return Kind() > 0 && setFloat("Command.Restart", 1) == 0; }, 3000); if (o is bool && (bool)o) { Thread.Sleep(2500); return true; } return false; }
        public static bool Launch()
        {
            Do(delegate { return run(IntPtr.Size == 8 ? 4 : 1); }, 5000);
            for (int i = 0; i < 16; i++) { if (Running) { Thread.Sleep(1500); return true; } Thread.Sleep(500); }
            return false;
        }
    }

    // ---------------------------------------------------------------- "Fix audio": find out why there is no sound and put it right
    static class FixAudio
    {
        class Device { public string Id, Name; public bool Default, Muted; public float Volume; }

        static readonly object one = new object();
        static bool hadOutput = true; // whether the output to go back to was there last time we looked

        public static void Start()
        {
            var t = new Thread(Watch) { IsBackground = true, Name = "sound watch" };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        // Sound calls can hang for good when Windows audio is stuck, so they never run on the thread that answers the page.
        static object Within(int wait, Func<object> work)
        {
            object result = null; Exception trouble = null;
            var t = new Thread(delegate() { try { result = work(); } catch (Exception e) { trouble = e; } }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            if (!t.Join(wait)) return null;
            if (trouble != null) Program.Log("fix audio", trouble);
            return result;
        }

        static IMMDeviceEnumerator Devices() { return (IMMDeviceEnumerator)new MMDeviceEnumeratorClass(); }

        static T Open<T>(IMMDevice d) where T : class
        {
            Guid iid = typeof(T).GUID; object o;
            return d.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? o as T : null;
        }

        static List<Device> Outputs()
        {
            var found = new List<Device>();
            IMMDeviceEnumerator all = Devices(); IMMDevice d; string standard = null; IMMDeviceCollection list; int count;
            if (all.GetDefaultAudioEndpoint(0, 0, out d) == 0 && d != null) d.GetId(out standard);
            if (all.EnumAudioEndpoints(0, 1, out list) != 0 || list == null) return null;
            list.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                if (list.Item(i, out d) != 0 || d == null) continue;
                var x = new Device { Name = AudioEngine.NameOf(d) };
                d.GetId(out x.Id); x.Default = x.Id == standard;
                var v = Open<IAudioEndpointVolume>(d);
                if (v != null) { v.GetMute(out x.Muted); v.GetMasterVolumeLevelScalar(out x.Volume); }
                found.Add(x);
            }
            return found;
        }

        static bool SetDefault(string id)
        {
            var policy = (IPolicyConfig)new PolicyConfigClass();
            bool ok = true;
            for (int role = 0; role < 3; role++) ok &= policy.SetDefaultEndpoint(id, role) == 0;
            return ok;
        }

        static string Short(string name) { int i = name.IndexOf(" ("); return i > 0 ? name.Substring(0, i) : name; }

        // Voicemeeter can keep only the first 31 letters of a device name.
        static bool Same(string a, string b) { int n = Math.Min(a.Length, b.Length); return n >= 8 && string.Compare(a, 0, b, 0, n, StringComparison.OrdinalIgnoreCase) == 0; }

        // Plenty of PCs don't have Voicemeeter, and some have it but don't use it. Only bother with it, and only
        // ever start it, when it is running or Windows is set to play through it.
        static bool UsesVoicemeeter(List<Device> outputs)
        {
            if (!Voicemeeter.Installed) return false;
            if (Settings.UsualName.StartsWith("Voicemeeter") || outputs != null && outputs.Exists(delegate(Device d) { return d.Default && d.Name.StartsWith("Voicemeeter"); })) return true;
            return Voicemeeter.Running;
        }

        static Dictionary<string, object> Line(string level, string text) { return new Dictionary<string, object> { { "level", level }, { "text", text } }; }

        public static object Report()
        {
            var lines = new List<object>(); var choices = new List<object>();
            var outputs = Within(5000, delegate { return Outputs(); }) as List<Device>;
            string missing = ""; bool mixer = UsesVoicemeeter(outputs);
            if (outputs == null) lines.Add(Line("bad", "Windows audio isn't answering. Use Restart Windows audio."));
            else
            {
                Device now = outputs.Find(delegate(Device d) { return d.Default; });
                Device usual = outputs.Find(delegate(Device d) { return d.Id == Settings.UsualOutput; });
                foreach (Device d in outputs) choices.Add(new Dictionary<string, object> { { "id", d.Id }, { "name", d.Name }, { "def", d.Default }, { "usual", d.Id == Settings.UsualOutput } });
                if (now == null) lines.Add(Line("bad", "Windows has no speakers or headphones to play through."));
                else
                {
                    if (now.Muted) lines.Add(Line("bad", Short(now.Name) + " is muted."));
                    else if (now.Volume < .01f) lines.Add(Line("bad", Short(now.Name) + " is turned down to 0."));
                    if (usual != null && usual != now) lines.Add(Line("bad", "Windows switched to " + Short(now.Name) + " instead of your usual " + Short(usual.Name) + "."));
                    else lines.Add(Line("ok", "Windows plays through " + Short(now.Name) + "."));
                }
                if (Settings.UsualOutput.Length > 0 && usual == null) lines.Add(Line("bad", "Your usual output, " + Short(Settings.UsualName) + ", is missing. Check that it's plugged in and switched on. If it's a monitor, wake it up."));
                string quiet = AudioEngine.Quiet;
                if (quiet.Length > 0) lines.Add(Line("wait", "Muted or turned down to 0 in Apps: " + quiet + ". Turn it up there if that's what you can't hear."));
                if (mixer)
                {
                    if (!Voicemeeter.Running) lines.Add(Line("bad", "Voicemeeter isn't running."));
                    else
                    {
                        string a1 = Voicemeeter.Output;
                        if (Voicemeeter.Muted) lines.Add(Line("bad", "Voicemeeter's A1 output is muted."));
                        if (a1.Length == 0) lines.Add(Line("ok", "Voicemeeter is running."));
                        else if (outputs.Exists(delegate(Device d) { return Same(d.Name, a1); })) lines.Add(Line("ok", "Voicemeeter plays through " + Short(a1) + "."));
                        else { missing = a1; lines.Add(Line("bad", "Voicemeeter plays through " + Short(a1) + ", which Windows can't see right now. If it's a monitor, wake it up.")); }
                    }
                }
            }
            return new Dictionary<string, object> { { "lines", lines }, { "outputs", choices }, { "auto", Settings.AutoFix }, { "voicemeeter", mixer }, { "missing", missing } };
        }

        // Plays a short chime and watches whether Windows really passes it on to the speakers.
        static void Chime(List<string> said)
        {
            object heard = Within(9000, delegate
            {
                IMMDevice d; if (Devices().GetDefaultAudioEndpoint(0, 0, out d) != 0 || d == null) return "";
                var meter = Open<IAudioMeterInformation>(d); float top = 0;
                const int rate = 44100, count = rate * 9 / 10;
                using (var m = new MemoryStream())
                {
                    var w = new BinaryWriter(m);
                    w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + count * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                    w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(count * 2);
                    for (int i = 0; i < count; i++)
                    {
                        double t = (double)i / rate, note = t < .3 ? 660 : 880, age = t < .3 ? t : t - .3;
                        w.Write((short)(6500 * Math.Min(1, age * 80) * Math.Exp(-age * 4) * Math.Sin(2 * Math.PI * note * t)));
                    }
                    m.Position = 0;
                    using (var player = new System.Media.SoundPlayer(m))
                    {
                        player.Load(); player.Play();
                        for (int i = 0; i < 45; i++) { float p; if (meter != null && meter.GetPeakValue(out p) == 0) top = Math.Max(top, p); Thread.Sleep(30); }
                    }
                }
                return (meter == null ? "?" : top > .002f ? "+" : "-") + Short(AudioEngine.NameOf(d));
            });
            string h = heard as string;
            if (h == null) said.Add("Windows audio didn't answer when I played a test sound. Use Restart Windows audio.");
            else if (h.Length == 0) said.Add("There is nothing to play a test sound through.");
            else if (h[0] == '?') said.Add("Played a test sound through " + h.Substring(1) + ". If you didn't hear it, check that device's own power and volume.");
            else if (h[0] == '+') said.Add("Played a test sound, and it reached " + h.Substring(1) + ". If you didn't hear it, check that device's own power and volume.");
            else said.Add("Played a test sound, but it never reached " + h.Substring(1) + ". Use Restart Windows audio.");
        }

        static void Repair(List<string> said)
        {
            bool mixer = false; int before = said.Count;
            Within(8000, delegate
            {
                List<Device> all = Outputs(); mixer = UsesVoicemeeter(all); if (all == null) return null;
                Device now = all.Find(delegate(Device d) { return d.Default; }), usual = all.Find(delegate(Device d) { return d.Id == Settings.UsualOutput; });
                if (usual != null && usual != now)
                {
                    if (SetDefault(usual.Id)) { said.Add("Switched Windows back to " + Short(usual.Name) + "."); now = usual; }
                    else said.Add("Windows wouldn't switch to " + Short(usual.Name) + ".");
                }
                if (now == null) return null;
                IMMDevice d2; IMMDeviceCollection list; int count; Guid none = Guid.Empty;
                Devices().EnumAudioEndpoints(0, 1, out list); list.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    string id; if (list.Item(i, out d2) != 0) continue;
                    d2.GetId(out id); if (id != now.Id) continue;
                    var v = Open<IAudioEndpointVolume>(d2); if (v == null) break;
                    if (now.Muted) { v.SetMute(false, ref none); said.Add("Unmuted " + Short(now.Name) + "."); }
                    if (now.Volume < .01f) { v.SetMasterVolumeLevelScalar(.5f, ref none); said.Add("Turned " + Short(now.Name) + " up to 50%."); }
                }
                return null;
            });
            if (!mixer) { if (said.Count == before) said.Add("Windows' output and volume look right, so there was nothing to change."); return; }
            if (Voicemeeter.Running)
            {
                if (Voicemeeter.Muted) { Voicemeeter.Unmute(); said.Add("Unmuted Voicemeeter's A1 output."); }
                said.Add(Voicemeeter.Restart() ? "Restarted Voicemeeter's audio engine." : "Voicemeeter didn't answer.");
            }
            else said.Add(Voicemeeter.Launch() ? "Started Voicemeeter." : "Voicemeeter didn't start. Open it on the PC.");
        }

        // Needs an administrator, so Windows shows its own approval prompt on the PC.
        static void RestartWindowsAudio(List<string> said)
        {
            const string script = "$n='Audiosrv','AudioEndpointBuilder'; $d=Get-Service $n -DependentServices | Where-Object {$_.Status -eq 'Running' -and $n -notcontains $_.Name}; " +
                "Stop-Service $n -Force; Start-Service AudioEndpointBuilder; Start-Service Audiosrv; $d | Start-Service -ErrorAction SilentlyContinue";
            try
            {
                using (Process p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -Command \"" + script + "\"") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }))
                    if (p != null && !p.WaitForExit(60000)) { said.Add("Windows is still restarting its audio. Give it a minute."); return; }
                said.Add("Restarted Windows audio.");
            }
            catch (System.ComponentModel.Win32Exception) { said.Add("Windows audio wasn't restarted, because the prompt on the PC wasn't approved."); return; }
            Thread.Sleep(2000);
            AudioEngine.Reset();
            if (Voicemeeter.Installed && Voicemeeter.Running && Voicemeeter.Restart()) said.Add("Restarted Voicemeeter's audio engine.");
            Chime(said);
            if (AudioEngine.Stuck) Program.Relaunch(); // our own volume loop got caught in the hang
        }

        public static object Act(string action, string id, bool on)
        {
            var said = new List<string>();
            if (!Monitor.TryEnter(one)) said.Add("A fix is already running. Give it a moment.");
            else
                try
                {
                    if (action == "run") { Repair(said); AudioEngine.Reset(); Chime(said); }
                    else if (action == "test") Chime(said);
                    else if (action == "windows") RestartWindowsAudio(said);
                    else if (action == "auto") 
                    {
                        if (on && Settings.UsualOutput.Length == 0) // it needs to know what to go back to
                        {
                            var all = Within(5000, delegate { return Outputs(); }) as List<Device>;
                            Device d = all == null ? null : all.Find(delegate(Device x) { return x.Default; });
                            if (d != null) { Settings.UsualOutput = d.Id; Settings.UsualName = d.Name; said.Add("I'll treat " + Short(d.Name) + " as your usual output."); }
                        }
                        Settings.AutoFix = on; Settings.Save();
                    }
                    else if (action == "output")
                    {
                        object name = Within(6000, delegate
                        {
                            List<Device> all = Outputs(); Device d = all == null ? null : all.Find(delegate(Device x) { return x.Id == id; });
                            return d != null && SetDefault(d.Id) ? d.Name : null;
                        });
                        if (name == null) said.Add("Windows wouldn't switch to that output.");
                        else { Settings.UsualOutput = id; Settings.UsualName = (string)name; Settings.Save(); said.Add("Windows now plays through " + Short((string)name) + ". I'll treat it as your usual output."); AudioEngine.Reset(); Chime(said); }
                    }
                    else if (action == "voicemeeter")
                    {
                        var all = Within(5000, delegate { return Outputs(); }) as List<Device>;
                        Device d = all == null ? null : all.Find(delegate(Device x) { return x.Default; });
                        if (d == null || d.Name.StartsWith("Voicemeeter")) said.Add("Pick your speakers or headphones first, then try again.");
                        else { said.Add(Voicemeeter.SetOutput(d.Name) ? "Voicemeeter now plays through " + Short(d.Name) + "." : "Voicemeeter wouldn't switch."); Thread.Sleep(1500); }
                    }
                }
                finally { Monitor.Exit(one); }
            return new Dictionary<string, object> { { "said", said }, { "report", Report() } };
        }

        // Optional: when the usual output (say, a monitor or a headset) disappears and comes back, go back to it without
        // being asked. With Voicemeeter in charge, it is Voicemeeter's own output that has to be reconnected.
        static void Watch()
        {
            bool wasMixer = false;
            while (true)
            {
                Thread.Sleep(4000);
                if (!Settings.AutoFix) { hadOutput = true; continue; }
                var all = Within(5000, delegate { return Outputs(); }) as List<Device>; if (all == null) continue;
                bool mixer = UsesVoicemeeter(all), has;
                if (mixer != wasMixer) { wasMixer = mixer; hadOutput = true; }
                if (mixer)
                {
                    string a1 = Voicemeeter.Output; if (a1.Length == 0) continue;
                    has = all.Exists(delegate(Device d) { return Same(d.Name, a1); });
                }
                else has = Settings.UsualOutput.Length == 0 || all.Exists(delegate(Device d) { return d.Id == Settings.UsualOutput; });
                if (has && !hadOutput && Monitor.TryEnter(one))
                    try
                    {
                        Thread.Sleep(3000);
                        if (mixer) Repair(new List<string>()); else Within(5000, delegate { return SetDefault(Settings.UsualOutput); });
                        AudioEngine.Reset();
                    }
                    finally { Monitor.Exit(one); }
                hadOutput = has;
            }
        }
    }

    // ---------------------------------------------------------------- Streamlabs Desktop
    // On this PC it answers on a local port with no setup. On another PC it uses the
    // Remote Control address and token from Streamlabs' settings.
    class RemoteLink : Stream
    {
        readonly ClientWebSocket socket = new ClientWebSocket();

        public RemoteLink(string host)
        {
            socket.Options.Proxy = null;
            using (var limit = new CancellationTokenSource(4000))
                Run(delegate { socket.ConnectAsync(new Uri("ws://" + (host.Contains(":") ? host : host + ":59650") + "/api/websocket"), limit.Token).Wait(); });
        }

        static void Run(Action a) { try { a(); } catch (Exception e) { throw new IOException("Streamlabs connection: " + e.GetBaseException().Message, e); } }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = 0;
            Run(delegate
            {
                WebSocketReceiveResult got = socket.ReceiveAsync(new ArraySegment<byte>(buffer, offset, count), CancellationToken.None).Result;
                n = got.MessageType == WebSocketMessageType.Close ? 0 : got.Count;
            });
            return n;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Run(delegate { socket.SendAsync(new ArraySegment<byte>(buffer, offset, count), WebSocketMessageType.Text, true, CancellationToken.None).Wait(); });
        }

        protected override void Dispose(bool disposing) { if (disposing) { try { socket.Abort(); } catch { } socket.Dispose(); } base.Dispose(disposing); }
        public override void Flush() { }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override long Seek(long o, SeekOrigin w) { throw new NotSupportedException(); }
        public override void SetLength(long l) { throw new NotSupportedException(); }
    }

    static class Streamlabs
    {
        static readonly object writeLock = new object();
        static Stream stream;
        static List<object> scenes, sources;
        static string active;
        static int lastReply;
        static volatile bool denied;
        static readonly AutoResetEvent wake = new AutoResetEvent(false);

        public static List<object> Sources { get { return sources ?? new List<object>(); } }

        // What a channel records: a sound device or a program. Streamlabs keeps its own levels to itself,
        // so when it runs on this PC the level is read from Windows, at the place the channel records from.
        class Capture { public string Device, Name, Exe; }
        static volatile Dictionary<string, Capture> captures = new Dictionary<string, Capture>();
        static readonly Dictionary<int, string> asked = new Dictionary<int, string>();
        static int nextAsk = 1000;

        static bool Records(string id) { return id.StartsWith("wasapi_") || id.StartsWith("dshow_input_"); } // never ask about web pages: their addresses can hold private keys

        static void AskCaptures()
        {
            if (Settings.StreamHost.Length > 0) return;
            foreach (Dictionary<string, object> source in Sources)
            {
                string id = (string)source["id"];
                if (!Records(id)) continue;
                int number;
                lock (asked) { if (asked.Count > 200) asked.Clear(); number = nextAsk = nextAsk >= 900000 ? 1000 : nextAsk + 1; asked[number] = id; }
                Send(number, "Source[" + Hub.Json.Serialize(id) + "]", "getSettings");
            }
        }

        static void TakeCapture(string id, object settings)
        {
            var c = new Capture();
            if (id.StartsWith("wasapi_process_output_capture_"))
            {
                string window = Get(settings, "window") as string ?? ""; // title:class:program
                c.Exe = window.Substring(window.LastIndexOf(':') + 1).Replace("#3A", ":").Replace("#22", "#");
            }
            else if (id.StartsWith("wasapi_")) c.Device = Get(settings, "device_id") as string ?? "default";
            else
            {
                object own = Get(settings, "use_custom_audio_device");
                string device = own is bool && (bool)own ? Get(settings, "audio_device_id") as string ?? "" : "";
                int end = device.IndexOf(':');
                c.Name = (end < 0 ? device : device.Substring(0, end)).Replace("#3A", ":").Replace("#22", "#");
            }
            var next = new Dictionary<string, Capture>(captures);
            next[id] = c; captures = next;
        }

        public static void AddLevels(Dictionary<string, float> peaks, List<Endpoint> endpoints, Dictionary<string, float> programs)
        {
            if (Settings.StreamHost.Length > 0) return;
            Dictionary<string, Capture> known = captures;
            foreach (Dictionary<string, object> source in Sources)
            {
                string id = (string)source["id"]; Capture c;
                if (!known.TryGetValue(id, out c)) continue;
                float level = 0;
                if (c.Exe != null) { if (c.Exe.Length == 0) continue; programs.TryGetValue(c.Exe, out level); } // a program that isn't running is simply silent
                else
                {
                    bool mic = !id.StartsWith("wasapi_output_capture_");
                    Endpoint e = endpoints.Find(delegate(Endpoint x) { return x.IsMic == mic && (c.Device == "default" ? x.IsDefault : c.Device != null ? x.Id == c.Device : x.Name == c.Name); });
                    if (e == null || !peaks.TryGetValue(e.Id, out level)) continue;
                }
                peaks[id] = level;
            }
        }

        public static void Reconnect()
        {
            Stream s = stream;
            if (s != null) try { s.Dispose(); } catch { }
            wake.Set();
        }

        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "streamlabs" }.Start(); }

        static Stream Open()
        {
            if (Settings.StreamHost.Length > 0) return new RemoteLink(Settings.StreamHost);
            var tcp = new TcpClient { NoDelay = true };
            try { tcp.Connect(IPAddress.Loopback, 28194); return tcp.GetStream(); }
            catch (SocketException) { tcp.Close(); }
            var pipe = new NamedPipeClientStream(".", "slobs", PipeDirection.InOut, PipeOptions.Asynchronous);
            try { pipe.Connect(100); return pipe; }
            catch { pipe.Dispose(); return null; }
        }

        static void Loop()
        {
            while (true)
            {
                int clients; lock (Hub.Sync) clients = Hub.Clients;
                if (clients == 0 || Settings.Obs) { Thread.Sleep(500); continue; }
                Stream s = null;
                try { s = Open(); } catch (IOException) { } catch (Exception e) { Program.Log("streamlabs", e); }
                if (s == null) { Publish("off"); wake.WaitOne(2500); continue; }

                scenes = null; sources = new List<object>(); active = null; live = ""; liveTrouble = ""; denied = false; lastReply = Environment.TickCount; stream = s;
                var reader = new Thread(Read) { IsBackground = true };
                reader.Start(s);
                try
                {
                    Publish("connecting");
                    if (Settings.StreamHost.Length > 0) Send(7, "TcpServerService", "auth", Settings.StreamToken);
                    Send(3, "ScenesService", "sceneSwitched");
                    Send(4, "ScenesService", "sceneAdded");
                    Send(5, "ScenesService", "sceneRemoved");
                    Send(6, "SceneCollectionsService", "collectionSwitched");
                    Send(13, "StreamingService", "streamingStatusChange");
                    Send(15, "TwitchService", "username"); // only the name, for chat: nothing that could sign in to the account
                    for (int tick = 0; reader.IsAlive && !denied && !Settings.Obs && Environment.TickCount - lastReply < 15000; tick++)
                    {
                        if (tick % 4 == 0) Send(1, "ScenesService", "getScenes"); // picks up renames; Streamlabs limits this call to 2 a second
                        Send(2, "ScenesService", "activeSceneId");
                        Send(8, "AudioService", "getSourcesForCurrentScene");
                        Send(9, "StreamingService", "getModel");
                        if (tick % 5 == 1) AskCaptures(); // now and then, in case a channel is pointed at something else
                        reader.Join(1000);
                    }
                }
                catch (IOException) { }
                catch (ObjectDisposedException) { }
                catch (Exception e) { Program.Log("streamlabs", e); }
                stream = null; s.Dispose();
                bool refused = denied;
                Publish(refused ? "denied" : "off");
                wake.WaitOne(refused ? 15000 : 1000);
            }
        }

        static void Send(int id, string resource, string method, params object[] args)
        {
            byte[] line = Encoding.UTF8.GetBytes(Hub.Json.Serialize(new Dictionary<string, object> {
                { "jsonrpc", "2.0" }, { "id", id }, { "method", method },
                { "params", new Dictionary<string, object> { { "resource", resource }, { "args", args } } } }) + "\n");
            lock (writeLock)
            {
                Stream s = stream;
                if (s == null) throw new IOException("Streamlabs is not connected");
                s.Write(line, 0, line.Length); s.Flush();
            }
        }

        // Going live: the state, when it began by this PC's clock, and the last attempt that Streamlabs turned down.
        static volatile string live = "", liveTrouble = "";
        static long liveSince; static int lastToggle; static bool toggled; static volatile string toggleId = "";
        static readonly DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static long NowMs { get { return (long)(DateTime.UtcNow - epoch).TotalMilliseconds; } }

        static void TakeLive(object model)
        {
            string now = Get(model, "streamingStatus") as string ?? "", time = Get(model, "streamingStatusTime") as string;
            foreach (string display in new[] { "vertical", "horizontal" }) // with two outputs, one that is live wins over one that is off
            {
                object d = Get(Get(model, "status"), display); string s = Get(d, "streaming") as string;
                if (s != null && s != "offline") { now = s; time = Get(d, "streamingTime") as string ?? time; }
            }
            if (now.Length == 0) return;
            string was = live;
            if (now == "live" && was != "live" && was != "reconnecting")
            {
                DateTime began;
                bool saw = was == "starting" || was == "offline"; // we watched it start, so our own clock is right even if the two PCs' clocks differ
                liveSince = !saw && time != null && DateTime.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out began) ? Math.Min(NowMs, (long)(began - epoch).TotalMilliseconds) : NowMs;
            }
            if (now == "live" || now == "offline" && was == "live") liveTrouble = "";
            live = now; Publish("on");
        }

        public static bool OnAir { get { string l = live; return l == "live" || l == "starting" || l == "reconnecting" || l == "ending"; } }
        public static object Live() { return new Dictionary<string, object> { { "state", live }, { "ms", live == "live" || live == "reconnecting" ? NowMs - liveSince : 0 } }; }

        // Streamlabs only has a toggle, so never press it unless that leads where the user wants to go.
        public static string GoLive(bool on)
        {
            lock (writeLock)
            {
                if (stream == null || live.Length == 0) return "Your streaming app isn't connected.";
                if (on ? live != "offline" : live == "offline" || live == "ending") return "";
                if (toggled && Environment.TickCount - lastToggle < 4000) return "Your streaming app is still working on the last press.";
                toggled = true; lastToggle = Environment.TickCount; liveTrouble = "";
                try { Send(20, "StreamingService", "toggleStreaming"); Send(9, "StreamingService", "getModel"); return ""; }
                catch { return "Your streaming app isn't connected."; }
            }
        }

        public static bool Switch(string id)
        {
            try { Send(10, "ScenesService", "makeSceneActive", id); return true; }
            catch { return false; }
        }

        public static bool SetAudio(string id, float? volume, bool? mute)
        {
            string source = "AudioSource[" + Hub.Json.Serialize(id) + "]";
            try
            {
                if (volume.HasValue) Send(11, source, "setDeflection", Math.Round(volume.Value, 2));
                if (mute.HasValue) Send(12, source, "setMuted", mute.Value);
                Send(8, "AudioService", "getSourcesForCurrentScene");
                return true;
            }
            catch { return false; }
        }

        static void Read(object o)
        {
            try
            {
                using (var r = new StreamReader((Stream)o, new UTF8Encoding(false)))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                        if (line.Length > 0) Handle(Hub.Json.DeserializeObject(line) as Dictionary<string, object>);
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Program.Log("streamlabs reply", e); }
        }

        static object Get(object o, string key)
        {
            var d = o as Dictionary<string, object>; object v;
            return d != null && d.TryGetValue(key, out v) ? v : null;
        }

        static void Handle(Dictionary<string, object> msg)
        {
            lastReply = Environment.TickCount;
            object result = Get(msg, "result");
            if (Get(result, "_type") as string == "EVENT")
            {
                string source = Get(result, "resourceId") as string ?? "";
                if (Get(result, "emitter") as string == "PROMISE")
                {
                    if (source == toggleId && Get(result, "isRejected") is bool && (bool)Get(result, "isRejected")) { liveTrouble = "Your stream couldn't start. Check your streaming app on its PC."; Publish("on"); }
                    return;
                }
                if (source.EndsWith(".streamingStatusChange")) { Send(9, "StreamingService", "getModel"); return; }
                if (source.EndsWith(".sceneSwitched")) { active = Get(Get(result, "data"), "id") as string ?? active; Publish("on"); Send(8, "AudioService", "getSourcesForCurrentScene"); }
                else Send(1, "ScenesService", "getScenes");
                return;
            }
            object id = Get(msg, "id");
            if (!(id is int)) return;
            if ((int)id >= 1000)
            {
                string about;
                lock (asked) { if (!asked.TryGetValue((int)id, out about)) return; asked.Remove((int)id); }
                if (result is Dictionary<string, object>) TakeCapture(about, result);
                return;
            }
            if ((int)id == 7) { if (!(result is bool && (bool)result)) denied = true; return; }
            if ((int)id == 9) { TakeLive(result); return; }
            if ((int)id == 15) { Chat.Found(result as string ?? ""); return; }
            if ((int)id == 20) { toggleId = Get(result, "resourceId") as string ?? ""; return; }
            if ((int)id == 1 && result is object[])
            {
                var list = new List<object>();
                foreach (object scene in (object[])result)
                    if (Get(scene, "id") is string)
                        list.Add(new Dictionary<string, object> { { "id", Get(scene, "id") }, { "name", Get(scene, "name") as string ?? "Untitled scene" } });
                bool any = false; foreach (object scene in (object[])result) foreach (object n in Get(scene, "nodes") as object[] ?? new object[0]) if ((Get(n, "sourceId") as string ?? "").StartsWith("dshow_input")) any = true;
                camera = any; scenes = list; Publish("on");
            }
            else if ((int)id == 8 && result is object[])
            {
                var list = new List<object>();
                foreach (object a in (object[])result)
                {
                    object hidden = Get(a, "mixerHidden"), level = Get(Get(a, "fader"), "deflection"), muted = Get(a, "muted");
                    if (!(Get(a, "sourceId") is string) || hidden is bool && (bool)hidden) continue;
                    list.Add(new Dictionary<string, object> { { "id", Get(a, "sourceId") }, { "name", Get(a, "name") as string ?? "Audio source" },
                        { "vol", level == null ? 0 : (int)Math.Round(Convert.ToDouble(level, CultureInfo.InvariantCulture) * 100) }, { "mute", muted is bool && (bool)muted } });
                }
                sources = list; Publish("on");
            }
            else if ((int)id == 2 && result is string) { active = (string)result; Publish("on"); }
        }

        static bool camera; // some scene has a video capture device: a webcam or a capture card
        static void Publish(string status)
        {
            if (Settings.Obs || status == "on" && scenes == null) return;
            var d = new Dictionary<string, object> { { "status", status }, { "host", Settings.StreamHost }, { "micLink", MicLink.Status } };
            if (status == "on") { d["scenes"] = scenes; d["active"] = active; d["sources"] = sources; if (camera) d["camera"] = true; if (live.Length > 0) d["live"] = new Dictionary<string, object> { { "state", live }, { "since", liveSince }, { "trouble", liveTrouble } }; }
            Hub.SetStreamlabs(d);
        }
    }

    // ---------------------------------------------------------------- OBS Studio
    // Uses the WebSocket server that is built into OBS 28 and newer (Tools, WebSocket Server Settings), on this PC or another.
    // The password itself is never sent: OBS asks a question that only someone who knows it can answer.
    static class Obs
    {
        class Channel { public string Name, Kind; public int Volume = -1; public bool Mute, HasMute; }

        const int Events = 1 | 2 | 4 | 8 | 64 | 1 << 16; // general, collections, scenes, inputs, outputs and the level meters
        static readonly object sendLock = new object(), data = new object();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static volatile ClientWebSocket socket;
        static volatile bool ready, denied;
        static int lastReply;
        static List<object> scenes; static string active; // these and the channels are guarded by data
        static readonly Dictionary<string, string> sceneNames = new Dictionary<string, string>();
        static readonly Dictionary<string, Channel> channels = new Dictionary<string, Channel>(); // the sounds in the scene that is on air
        static readonly Dictionary<string, string> kinds = new Dictionary<string, string>();
        static Dictionary<string, float> levels = new Dictionary<string, float>(); static int levelsAt;

        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "obs" }.Start(); }

        public static void Reconnect()
        {
            ClientWebSocket s = socket; if (s != null) try { s.Abort(); } catch { }
            Publish("connecting"); wake.Set();
        }

        static void Loop()
        {
            while (true)
            {
                int clients; lock (Hub.Sync) clients = Hub.Clients;
                if (clients == 0 || !Settings.Obs) { wake.WaitOne(500); continue; }
                string host = Settings.ObsHost.Length > 0 ? Settings.ObsHost : "127.0.0.1:4455";
                var s = new ClientWebSocket(); s.Options.Proxy = null;
                try { using (var limit = new CancellationTokenSource(4000)) s.ConnectAsync(new Uri("ws://" + (host.Contains(":") ? host : host + ":4455") + "/"), limit.Token).Wait(); }
                catch (Exception) { s.Dispose(); Publish("off"); wake.WaitOne(2500); continue; }

                lock (data) { scenes = null; active = null; sceneNames.Clear(); channels.Clear(); kinds.Clear(); levels = new Dictionary<string, float>(); }
                ready = denied = false; live = ""; liveTrouble = ""; lastReply = Environment.TickCount; socket = s;
                var reader = new Thread(Read) { IsBackground = true }; reader.Start(s);
                try
                {
                    Publish("connecting");
                    for (int tick = 0; reader.IsAlive && !denied && Settings.Obs && Environment.TickCount - lastReply < 15000; tick++)
                    {
                        if (ready)
                        {
                            Ask("scenes", "GetSceneList"); Ask("stream", "GetStreamStatus");
                            if (tick % 3 == 0) Ask("inputs", "GetInputList");
                            if (tick % 3 == 1) AskChannels(); // events tell us at once; this is in case one was missed
                        }
                        reader.Join(ready ? 1000 : 100);
                    }
                }
                catch (IOException) { }
                catch (Exception e) { Program.Log("obs", e); }
                socket = null; ready = false; live = ""; try { s.Abort(); } catch { } s.Dispose();
                lock (data) channels.Clear();
                bool refused = denied;
                Publish(refused ? "denied" : "off");
                wake.WaitOne(refused ? 15000 : 1000);
            }
        }

        static void Send(int op, object d)
        {
            byte[] text = Encoding.UTF8.GetBytes(Hub.Json.Serialize(new Dictionary<string, object> { { "op", op }, { "d", d } }));
            lock (sendLock)
            {
                ClientWebSocket s = socket;
                if (s == null) throw new IOException("OBS is not connected");
                try { using (var limit = new CancellationTokenSource(4000)) s.SendAsync(new ArraySegment<byte>(text), WebSocketMessageType.Text, true, limit.Token).Wait(); }
                catch (Exception e) { throw new IOException("OBS connection: " + e.GetBaseException().Message, e); }
            }
        }

        static void Ask(string id, string type, params object[] pairs)
        {
            var about = new Dictionary<string, object>();
            for (int i = 0; i < pairs.Length; i += 2) about[(string)pairs[i]] = pairs[i + 1];
            Send(6, new Dictionary<string, object> { { "requestType", type }, { "requestId", id }, { "requestData", about } });
        }

        static void AskChannels()
        {
            var now = new List<KeyValuePair<string, string>>();
            lock (data) foreach (var c in channels) now.Add(new KeyValuePair<string, string>(c.Key, c.Value.Name));
            foreach (var c in now) AskChannel(c.Key, c.Value);
        }
        static void AskChannel(string id, string name) { Ask("vol:" + id, "GetInputVolume", "inputName", name); Ask("mute:" + id, "GetInputMute", "inputName", name); }

        static void Read(object o)
        {
            var s = (ClientWebSocket)o; var part = new ArraySegment<byte>(new byte[32768]);
            try
            {
                while (true)
                    using (var all = new MemoryStream())
                    {
                        WebSocketReceiveResult got;
                        do
                        {
                            got = s.ReceiveAsync(part, CancellationToken.None).Result;
                            if (got.MessageType == WebSocketMessageType.Close) { if ((int)(s.CloseStatus ?? 0) == 4009) denied = true; return; }
                            all.Write(part.Array, 0, got.Count);
                            if (all.Length > 16 * 1024 * 1024) return;
                        } while (!got.EndOfMessage);
                        lastReply = Environment.TickCount;
                        var msg = Hub.Json.DeserializeObject(Encoding.UTF8.GetString(all.ToArray())) as Dictionary<string, object>;
                        if (msg != null) Handle(msg);
                    }
            }
            catch (AggregateException) { }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Program.Log("obs reply", e); }
        }

        static object Get(object o, string key) { var d = o as Dictionary<string, object>; object v; return d != null && d.TryGetValue(key, out v) ? v : null; }
        static bool Yes(object o) { return o is bool && (bool)o; }
        static double Number(object o) { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static string Id(object thing, string kind) { return "obs-" + (Get(thing, kind + "Uuid") as string ?? Get(thing, kind + "Name") as string); } // older versions have names only
        static string Hash(string text) { using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text))); }

        static void Handle(Dictionary<string, object> msg)
        {
            int op = (int)Number(Get(msg, "op")); object d = Get(msg, "d");
            if (op == 0)
            {
                var me = new Dictionary<string, object> { { "rpcVersion", 1 }, { "eventSubscriptions", Events } };
                object puzzle = Get(d, "authentication");
                if (puzzle != null)
                {
                    if (Settings.ObsPassword.Length == 0) { denied = true; return; }
                    me["authentication"] = Hash(Hash(Settings.ObsPassword + Get(puzzle, "salt")) + Get(puzzle, "challenge"));
                }
                Send(1, me);
            }
            else if (op == 2) { ready = true; Ask("scenes", "GetSceneList"); Ask("inputs", "GetInputList"); Ask("stream", "GetStreamStatus"); }
            else if (op == 5) Event(Get(d, "eventType") as string ?? "", Get(d, "eventData"));
            else if (op == 7) Reply(Get(d, "requestId") as string ?? "", Yes(Get(Get(d, "requestStatus"), "result")), Get(d, "responseData"));
        }

        static void Event(string type, object d)
        {
            if (type == "InputVolumeMeters") { TakeLevels(Get(d, "inputs") as object[] ?? new object[0]); return; }
            if (type == "CurrentProgramSceneChanged") { lock (data) active = Id(d, "scene"); Publish("on"); }
            else if (type == "InputVolumeChanged") Update(Id(d, "input"), Fader(Number(Get(d, "inputVolumeMul"))), null);
            else if (type == "InputMuteStateChanged") Update(Id(d, "input"), null, Yes(Get(d, "inputMuted")));
            else if (type == "StreamStateChanged") TakeOutput(Get(d, "outputState") as string ?? "");
            else if (type.StartsWith("Scene") || type == "CurrentSceneCollectionChanged") Ask("scenes", "GetSceneList");
            else if (type == "InputCreated" || type == "InputNameChanged") Ask("inputs", "GetInputList");
        }

        static void Reply(string id, bool ok, object d)
        {
            if (!ok)
            {
                if (id == "start" || id == "stop") { liveTrouble = id == "start" ? "Your stream couldn't start. Check your streaming app on its PC." : live == "starting" ? "Your stream is still starting. Try again in a moment." : "Your stream couldn't end. Check your streaming app on its PC."; Publish("on"); }
                return;
            }
            if (id == "scenes")
            {
                object[] all = Get(d, "scenes") as object[] ?? new object[0];
                lock (data)
                {
                    scenes = new List<object>(); sceneNames.Clear();
                    for (int i = all.Length - 1; i >= 0; i--) // OBS lists them from the bottom up
                    {
                        string name = Get(all[i], "sceneName") as string ?? "", key = Id(all[i], "scene");
                        sceneNames[key] = name; scenes.Add(new Dictionary<string, object> { { "id", key }, { "name", name } });
                    }
                    active = Get(d, "currentProgramSceneUuid") is string ? "obs-" + Get(d, "currentProgramSceneUuid") : "obs-" + Get(d, "currentProgramSceneName");
                    if (!sceneNames.ContainsKey(active)) foreach (var s in sceneNames) if (s.Value == Get(d, "currentProgramSceneName") as string) { active = s.Key; break; }
                }
                Publish("on");
            }
            else if (id == "inputs")
            {
                lock (data)
                {
                    kinds.Clear();
                    foreach (object x in Get(d, "inputs") as object[] ?? new object[0])
                    {
                        string key = Id(x, "input"); Channel c; kinds[key] = Get(x, "inputKind") as string ?? "";
                        if (channels.TryGetValue(key, out c)) { c.Kind = kinds[key]; c.Name = Get(x, "inputName") as string ?? c.Name; }
                    }
                }
                Publish("on");
            }
            else if (id == "stream") TakeStream(d);
            else if (id.StartsWith("vol:")) Update(id.Substring(4), Fader(Number(Get(d, "inputVolumeMul"))), null);
            else if (id.StartsWith("mute:")) Update(id.Substring(5), null, Yes(Get(d, "inputMuted")));
        }

        static void Update(string id, int? volume, bool? mute)
        {
            lock (data)
            {
                Channel c; if (!channels.TryGetValue(id, out c)) return;
                if (volume.HasValue) c.Volume = volume.Value;
                if (mute.HasValue) { c.Mute = mute.Value; c.HasMute = true; }
            }
            Publish("on");
        }

        // The meters come 20 times a second and name every sound that is part of what goes out, also inside nested scenes.
        static void TakeLevels(object[] inputs)
        {
            var next = new Dictionary<string, float>(); var fresh = new List<KeyValuePair<string, string>>(); bool changed = false;
            lock (data)
            {
                foreach (object x in inputs)
                {
                    string name = Get(x, "inputName") as string; if (name == null) continue;
                    string id = Id(x, "input"); double peak = 0;
                    foreach (object side in Get(x, "inputLevelsMul") as object[] ?? new object[0]) { var v = side as object[]; if (v != null && v.Length > 1) peak = Math.Max(peak, Number(v[1])); }
                    next[id] = (float)peak;
                    if (channels.ContainsKey(id)) continue;
                    string kind; kinds.TryGetValue(id, out kind);
                    channels[id] = new Channel { Name = name, Kind = kind }; fresh.Add(new KeyValuePair<string, string>(id, name)); changed = true;
                }
                foreach (string id in new List<string>(channels.Keys)) if (!next.ContainsKey(id)) { channels.Remove(id); changed = true; }
                levels = next; levelsAt = Environment.TickCount;
            }
            foreach (var c in fresh) AskChannel(c.Key, c.Value);
            if (changed) Publish("on");
        }

        public static void AddLevels(Dictionary<string, float> peaks)
        {
            lock (data) foreach (var l in levels) peaks[l.Key] = Environment.TickCount - levelsAt < 600 ? l.Value : 0;
        }

        // The same scale as the faders in OBS, so that both show the same position.
        static int Fader(double mul)
        {
            double db = mul <= 0 ? -200 : 20 * Math.Log10(mul);
            return db >= 0 ? 100 : db <= -96 ? 0 : (int)Math.Round((Math.Log10(102) - Math.Log10(6 - db)) / (Math.Log10(102) - Math.Log10(6)) * 100);
        }
        static double Mul(double at) { return at >= 1 ? 1 : at <= 0 ? 0 : Math.Pow(10, (6 - 102 * Math.Pow(17, -at)) / 20); }

        static volatile string live = "", liveTrouble = "";
        static long liveSince; static int changedAt, lastPress; static bool pressed, stopping;
        static long NowMs { get { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; } }

        static void TakeStream(object d)
        {
            bool on = Yes(Get(d, "outputActive")); int since = Environment.TickCount - changedAt;
            if (on)
            {
                long began = NowMs - (long)Number(Get(d, "outputDuration"));
                if (live != "live" && live != "reconnecting" || Math.Abs(began - liveSince) > 3000) liveSince = began;
                if (live != "ending" || since > 20000) SetLive(Yes(Get(d, "outputReconnecting")) ? "reconnecting" : "live");
            }
            else if (live != "starting" || since > 30000) SetLive("offline");
            Publish("on");
        }

        static void TakeOutput(string state)
        {
            if (state.EndsWith("_STARTING")) { stopping = false; SetLive("starting"); }
            else if (state.EndsWith("_STARTED")) { liveSince = NowMs; SetLive("live"); }
            else if (state.EndsWith("_RECONNECTING")) SetLive("reconnecting");
            else if (state.EndsWith("_RECONNECTED")) SetLive("live");
            else if (state.EndsWith("_STOPPING")) SetLive("ending");
            else if (state.EndsWith("_STOPPED")) { bool failed = live == "starting" && !stopping; SetLive("offline"); if (failed) liveTrouble = "Your stream couldn't start. Check your streaming app on its PC."; }
            Publish("on");
        }

        static void SetLive(string now)
        {
            if (now == live) return;
            if (now == "live" || now == "starting") liveTrouble = "";
            live = now; changedAt = Environment.TickCount;
        }

        public static bool OnAir { get { string l = live; return l.Length > 0 && l != "offline"; } }
        public static object Live() { return new Dictionary<string, object> { { "state", live }, { "ms", live == "live" || live == "reconnecting" ? NowMs - liveSince : 0 } }; }

        public static string GoLive(bool on)
        {
            if (!ready || live.Length == 0) return "Your streaming app isn't connected.";
            if (on ? live != "offline" : live == "offline" || live == "ending") return "";
            if (pressed && Environment.TickCount - lastPress < 4000) return "Your streaming app is still working on the last press.";
            pressed = true; lastPress = Environment.TickCount; liveTrouble = ""; stopping = !on;
            try { Ask(on ? "start" : "stop", on ? "StartStream" : "StopStream"); return ""; } catch (IOException) { return "Your streaming app isn't connected."; }
        }

        public static bool Switch(string id)
        {
            string name; lock (data) if (!sceneNames.TryGetValue(id, out name)) return false;
            if (!ready) return false;
            try { Ask("scene", "SetCurrentProgramScene", "sceneName", name); return true; } catch (IOException) { return false; }
        }

        public static bool SetAudio(string id, float? volume, bool? mute)
        {
            Channel c; lock (data) if (!channels.TryGetValue(id, out c)) return false;
            if (!ready) return false;
            try
            {
                if (volume.HasValue) Ask("set", "SetInputVolume", "inputName", c.Name, "inputVolumeMul", Mul(Math.Round(volume.Value, 2)));
                if (mute.HasValue) Ask("set", "SetInputMute", "inputName", c.Name, "inputMuted", mute.Value);
                AskChannel(id, c.Name); return true; // shown once OBS says so, not before
            }
            catch (IOException) { return false; }
        }

        static void Publish(string status)
        {
            lock (data)
            {
                if (!Settings.Obs || status == "on" && (scenes == null || !ready)) return;
                var d = new Dictionary<string, object> { { "status", status }, { "kind", "obs" }, { "host", Settings.ObsHost }, { "micLink", "" } };
                if (status == "on")
                {
                    var list = new List<KeyValuePair<string, Channel>>();
                    foreach (var c in channels) if (c.Value.Kind != null && c.Value.Volume >= 0 && c.Value.HasMute) list.Add(c);
                    list.Sort(delegate(KeyValuePair<string, Channel> a, KeyValuePair<string, Channel> b)
                    {
                        int n = IsMic(b.Value).CompareTo(IsMic(a.Value)); if (n == 0) n = string.Compare(a.Value.Name, b.Value.Name, StringComparison.OrdinalIgnoreCase);
                        return n != 0 ? n : string.CompareOrdinal(a.Key, b.Key);
                    });
                    var sources = new List<object>();
                    foreach (var c in list) sources.Add(new Dictionary<string, object> { { "id", c.Key }, { "name", c.Value.Name }, { "vol", c.Value.Volume }, { "mute", c.Value.Mute }, { "mic", IsMic(c.Value) } });
                    d["scenes"] = scenes; d["active"] = active; d["sources"] = sources; if (kinds.ContainsValue("dshow_input")) d["camera"] = true;
                    if (live.Length > 0) d["live"] = new Dictionary<string, object> { { "state", live }, { "since", liveSince }, { "trouble", liveTrouble } };
                }
                Hub.SetStreamlabs(d);
            }
        }
        static bool IsMic(Channel c) { return c.Kind.EndsWith("_input_capture"); } // the sound input of Windows, a Mac or Linux
    }

    // Whichever streaming app was chosen. The page gets both in the same shape.
    static class Studio
    {
        public static bool OnAir { get { return Settings.Obs ? Obs.OnAir : Streamlabs.OnAir; } }
        public static object Live() { return Settings.Obs ? Obs.Live() : Streamlabs.Live(); }
        public static string GoLive(bool on) { return Settings.Obs ? Obs.GoLive(on) : Streamlabs.GoLive(on); }
        public static bool Switch(string id) { return Settings.Obs ? Obs.Switch(id) : Streamlabs.Switch(id); }
        public static bool SetAudio(string id, float? volume, bool? mute) { return Settings.Obs ? Obs.SetAudio(id, volume, mute) : Streamlabs.SetAudio(id, volume, mute); }
        public static void Reconnect() { Streamlabs.Reconnect(); if (Settings.Obs) { Chat.Found(""); Obs.Reconnect(); } MicLink.Reconnect(); }
    }

    // ---------------------------------------------------------------- updates
    // Looks at Desk Mixer's releases on GitHub now and then. Nothing is downloaded until someone presses Update, and only
    // that one project's release can ever be installed. The new version is built next to the old one, which keeps running
    // until the build has worked.
    static class Update
    {
        static string api = "https://api.github.com/repos/xlshot/DeskMixer/releases/latest", files = "https://github.com/xlshot/DeskMixer/releases/download/";
        const string Package = "DeskMixer-Setup.zip";
        public static readonly string Current = Assembly.GetExecutingAssembly().GetName().Version.ToString(2);
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly object one = new object();
        static string latest = "", notes = "", url = "", digest = "", status = "none", step = ""; // step: "download", "check" or "build" while working
        static int percent; // of the download

        public static string Ready { get { return latest; } }
        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "updates" }.Start(); }
        public static void Wake() { wake.Set(); }

        static void Loop()
        {
            wake.WaitOne(20000);
            while (true)
            {
                if (Settings.CheckUpdates) lock (one) Look();
                wake.WaitOne(TimeSpan.FromHours(8));
            }
        }

        static void Say(string now, string why)
        {
            status = now;
            Hub.SetUpdate(new Dictionary<string, object> { { "current", Current }, { "status", now }, { "latest", latest }, { "notes", notes }, { "trouble", why }, { "step", step }, { "percent", percent } });
        }
        static void Step(string what, int done) { step = what; percent = done; Say("working", ""); }

        // Someone pressed Check for updates. Gives the reason when it didn't work; what was found shows up in the state.
        public static string Check()
        {
            if (!Monitor.TryEnter(one, 20000)) return ""; // already updating, which the page shows
            try { return status == "working" || Look() ? "" : "Couldn't reach GitHub. Try again in a bit."; }
            finally { Monitor.Exit(one); }
        }

        static HttpWebRequest Ask(string address)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2, which older Windows doesn't offer by itself
            var ask = (HttpWebRequest)WebRequest.Create(address);
            ask.UserAgent = "DeskMixer/" + Current; ask.Timeout = 15000; ask.ReadWriteTimeout = 30000; return ask;
        }

        static bool Look()
        {
            try
            {
                Dictionary<string, object> d;
                using (var r = Ask(api).GetResponse()) using (var t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) d = Hub.Json.DeserializeObject(t.ReadToEnd()) as Dictionary<string, object>;
                Version theirs, mine = new Version(Current);
                if (d == null || !Version.TryParse(Text(d, "tag_name").TrimStart('v'), out theirs)) return false;
                theirs = new Version(theirs.Major, theirs.Minor);
                latest = url = digest = notes = "";
                object assets;
                if (theirs > mine && d.TryGetValue("assets", out assets) && assets is object[])
                    foreach (object x in (object[])assets)
                    {
                        var a = x as Dictionary<string, object>;
                        if (a == null || Text(a, "name") != Package || !Text(a, "browser_download_url").StartsWith(files) || !Text(a, "digest").StartsWith("sha256:")) continue;
                        url = Text(a, "browser_download_url"); digest = Text(a, "digest").Substring(7).ToLowerInvariant(); latest = theirs.ToString(2);
                        notes = Text(d, "body"); if (notes.Length > 1500) notes = notes.Substring(0, 1500);
                    }
                Say(latest.Length > 0 ? "ready" : "none", ""); return true;
            }
            catch (WebException) { return false; } // offline, or nothing released yet
            catch (Exception e) { Program.Log("updates", e); return false; }
        }

        static string Text(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) ? v as string ?? "" : ""; }

        // Gives the reason when it can't start. Otherwise it works on in the background and the app restarts by itself.
        public static string Install()
        {
            if (Studio.OnAir) return "You're live. Update after your stream, because the mixer restarts.";
            if (!Monitor.TryEnter(one)) return "An update is already being installed.";
            try
            {
                if (status == "working") return "An update is already being installed.";
                if (latest.Length == 0 && !Look()) return "Couldn't reach GitHub to look for an update.";
                if (!Settings.Obs && Settings.MicLink.Length > 0 && Settings.StreamHost.Length > 0) MicLink.Post("/api/update", "{}"); // the Desk Mixer on the Streamlabs PC too
                if (latest.Length == 0) return "";
                Step("download", 0);
            }
            finally { Monitor.Exit(one); }
            new Thread(Work) { IsBackground = true, Name = "update" }.Start();
            return "";
        }

        static void Work()
        {
            lock (one)
                try
                {
                    string setup = Prepare(Path.Combine(Settings.Folder, "update"));
                    Step("build", 100);
                    var start = new ProcessStartInfo("cmd.exe", "/d /c \"\"" + setup + "\" /update\"") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetDirectoryName(setup) }; // through the shell, so that Setup doesn't hold on to our ports
                    using (Process p = Process.Start(start))
                        if (!p.WaitForExit(120000) || p.ExitCode != 0) throw new InvalidDataException("The new version couldn't be installed on this PC."); // when it works, this app is closed before getting here
                    throw new InvalidDataException("The new version didn't start.");
                }
                catch (InvalidDataException e) { Say("failed", e.Message + " You still have " + Current + "."); }
                catch (Exception e) { Program.Log("updates", e); Say("failed", "The download didn't work. You still have " + Current + "."); }
        }

        // Downloads the release, makes sure it is the file GitHub says it is, and unpacks it. Gives the path of its Setup.
        static string Prepare(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string zip = Path.Combine(folder, Package);
            using (var r = Ask(url).GetResponse()) using (Stream from = r.GetResponseStream()) using (var to = File.Create(zip))
            {
                var part = new byte[16384]; int n; long all = 0, size = r.ContentLength;
                while ((n = from.Read(part, 0, part.Length)) > 0) { all += n; if (all > 20000000) throw new InvalidDataException("The download is far too big."); to.Write(part, 0, n);
                    int now = size > 0 ? (int)Math.Min(100, all * 100 / size) : 0; if (now >= percent + 5) Step("download", now); }
            }
            Step("check", 100);
            using (var sha = SHA256.Create()) using (var f = File.OpenRead(zip))
                if (BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant() != digest) throw new InvalidDataException("The download was damaged.");
            // looked up while running, so that building Desk Mixer needs nothing extra
            Assembly.Load("System.IO.Compression.FileSystem, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089").GetType("System.IO.Compression.ZipFile")
                .GetMethod("ExtractToDirectory", new[] { typeof(string), typeof(string) }).Invoke(null, new object[] { zip, Path.Combine(folder, "new") });
            string setup = Path.Combine(folder, "new", "DeskMixer", "Setup.bat");
            if (!File.Exists(setup)) throw new InvalidDataException("The download is missing its Setup.");
            return setup;
        }
    }

    // ---------------------------------------------------------------- Twitch chat, read only
    // Anyone may read a public Twitch chat without signing in, so all this needs is the channel's name. It can't write.
    static class Chat
    {
        static string server = "irc.chat.twitch.tv"; static int port = 6697; static bool secure = true;
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly LinkedList<KeyValuePair<int, object>> lines = new LinkedList<KeyValuePair<int, object>>(); // guarded by Hub.Sync
        static volatile TcpClient link; static volatile bool joined;

        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "chat" }.Start(); }

        // Accepts a name, @name or a twitch.tv address. An empty name turns chat off. Gives null when it can't be a name.
        public static string Clean(string text)
        {
            text = text.Trim().ToLowerInvariant();
            int i = text.IndexOf("twitch.tv/"); if (i >= 0) text = text.Substring(i + 10);
            text = text.TrimStart('@').Split('/', '?')[0];
            return text.Length == 0 || Regex.IsMatch(text, "^[a-z0-9_]{2,25}$") ? text : null;
        }

        static volatile string found = ""; // the Twitch account Streamlabs is signed in to, used unless someone typed another name
        static string Channel { get { return Settings.ChatChannel.Length > 0 ? Settings.ChatChannel : found; } }
        public static void Wake() { wake.Set(); }
        public static bool Named { get { return Channel.Length > 0; } }
        public static volatile string Status = "setup";
        public static List<KeyValuePair<int, object>> Copy() { lock (Hub.Sync) return new List<KeyValuePair<int, object>>(lines); }
        static bool Wanted { get { return Overlay.On || Settings.WantsChat; } } // by the chat panel on some device, or by the overlay

        public static void Found(string name)
        {
            name = Clean(name) ?? ""; if (name == found) return;
            string was = Channel; found = name;
            if (Channel != was) Restart(); else wake.Set();
        }

        public static void Join(string channel) { Settings.ChatChannel = channel; Settings.Save(); Restart(); }

        static void Restart()
        {
            lock (Hub.Sync) { lines.Clear(); }
            Add(new Dictionary<string, object> { { "clear", true } });
            TcpClient c = link; if (c != null) c.Close();
            Say(Channel.Length == 0 ? "setup" : "connecting"); wake.Set();
        }

        static void Say(string status) { Status = status; Hub.SetChat(new Dictionary<string, object> { { "status", status }, { "channel", Channel }, { "auto", found } }); }

        static void Add(object line)
        {
            lock (Hub.Sync)
            {
                lines.AddLast(new KeyValuePair<int, object>(++Hub.ChatVersion, line));
                while (lines.Count > 120) lines.RemoveFirst();
                Monitor.PulseAll(Hub.Sync);
            }
        }

        public static string Since(int seen) // call with Hub.Sync held
        {
            var news = new List<object>();
            foreach (var l in lines) if (l.Key > seen) news.Add(l.Value);
            return news.Count == 0 ? null : Hub.Json.Serialize(news);
        }

        static void Loop()
        {
            while (true)
            {
                int clients; lock (Hub.Sync) clients = Hub.Clients;
                string channel = Channel;
                if (channel.Length == 0) { Say("setup"); wake.WaitOne(); continue; }
                if (clients == 0 && !Overlay.On || !Wanted) { // never contact Twitch for people who don't show chat
                    if (Wanted) Say("connecting"); wake.WaitOne(1000); continue; }
                Say("connecting"); joined = false;
                Thread reader = null;
                try
                {
                    var c = new TcpClient(); link = c;
                    IAsyncResult dialing = c.BeginConnect(server, port, null, null);
                    if (dialing.AsyncWaitHandle.WaitOne(8000))
                    {
                        c.EndConnect(dialing); c.SendTimeout = 8000; c.ReceiveTimeout = 420000; // Twitch says hello about every 5 minutes
                        Stream s = c.GetStream();
                        if (secure) { var tls = new SslStream(s); tls.AuthenticateAsClient(server, null, (System.Security.Authentication.SslProtocols)3072, true); s = tls; }
                        reader = new Thread(delegate() { Read(s, channel); }) { IsBackground = true }; reader.Start();
                        Write(s, "CAP REQ :twitch.tv/tags twitch.tv/commands"); Write(s, "NICK justinfan" + new Random().Next(10000, 99999)); Write(s, "JOIN #" + channel);
                        int idle = 0;
                        for (int i = 0; !reader.Join(1000) && Channel == channel && Wanted; i++)
                        {
                            if (i == 10 && !joined) Say("missing"); // Twitch stays silent when there is no such channel
                            lock (Hub.Sync) idle = Hub.Clients == 0 && !Overlay.On ? idle + 1 : 0;
                            if (idle > 60) break; // nobody is looking
                        }
                    }
                }
                catch (IOException) { }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
                catch (Exception e) { Program.Log("chat", e); }
                TcpClient old = link; link = null; if (old != null) old.Close();
                if (Channel == channel) { Say("connecting"); wake.WaitOne(4000); }
            }
        }

        static void Write(Stream s, string line) { byte[] b = Encoding.UTF8.GetBytes(line + "\r\n"); lock (wake) { s.Write(b, 0, b.Length); s.Flush(); } }

        static void Read(Stream s, string channel)
        {
            try
            {
                using (var r = new StreamReader(s, new UTF8Encoding(false)))
                {
                    string line;
                    while ((line = r.ReadLine()) != null && Channel == channel)
                        if (line.StartsWith("PING")) Write(s, "PONG" + line.Substring(4)); else Take(line);
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Program.Log("chat", e); }
        }

        static string Tag(Dictionary<string, string> tags, string key) { string v; return tags.TryGetValue(key, out v) ? v : ""; }

        static void Take(string line) // @tags :who COMMAND #channel :text
        {
            var tags = new Dictionary<string, string>(); string who = "", text = "";
            if (line.StartsWith("@"))
            {
                int end = line.IndexOf(' '); if (end < 0) return;
                foreach (string pair in line.Substring(1, end - 1).Split(';'))
                {
                    int e = pair.IndexOf('='); if (e < 0) continue;
                    tags[pair.Substring(0, e)] = pair.Substring(e + 1).Replace("\\s", " ").Replace("\\:", ";").Replace("\\r", "").Replace("\\n", " ").Replace("\\\\", "\\");
                }
                line = line.Substring(end + 1);
            }
            if (line.StartsWith(":")) { int end = line.IndexOf(' '); if (end < 0) return; who = line.Substring(1, end - 1).Split('!')[0]; line = line.Substring(end + 1); }
            int colon = line.IndexOf(" :"); if (colon >= 0) { text = line.Substring(colon + 2); line = line.Substring(0, colon); }
            string command = line.Split(' ')[0], name = Tag(tags, "display-name"), badges = "," + Tag(tags, "badges");
            if (command == "ROOMSTATE") { joined = true; Say("on"); }
            else if (command == "PRIVMSG")
            {
                bool me = text.StartsWith("\u0001ACTION "); if (me) text = text.Substring(8).TrimEnd('\u0001');
                Add(new Dictionary<string, object> { { "id", Tag(tags, "id") }, { "login", who }, { "name", name.Length > 0 ? name : who }, { "color", Tag(tags, "color") }, { "text", text },
                    { "role", badges.Contains(",broadcaster/") ? "host" : badges.Contains(",moderator/") ? "mod" : badges.Contains(",vip/") ? "vip" : "" } });
            }
            else if (command == "USERNOTICE") Add(new Dictionary<string, object> { { "id", Tag(tags, "id") }, { "login", Tag(tags, "login") }, { "event", Tag(tags, "system-msg") }, { "text", text } });
            else if (command == "CLEARMSG") Drop("id", Tag(tags, "target-msg-id"));
            else if (command == "CLEARCHAT") { if (text.Length > 0) Drop("login", text); else { lock (Hub.Sync) lines.Clear(); Add(new Dictionary<string, object> { { "clear", true } }); } }
            else if (command == "RECONNECT") { TcpClient c = link; if (c != null) c.Close(); }
        }

        // A message a moderator removed must go everywhere, including from what a device that opens later is given.
        static void Drop(string by, string value)
        {
            if (value.Length == 0) return;
            lock (Hub.Sync)
                for (var n = lines.First; n != null; )
                {
                    var next = n.Next; object v;
                    if (((Dictionary<string, object>)n.Value.Value).TryGetValue(by, out v) && v as string == value) lines.Remove(n);
                    n = next;
                }
            Add(new Dictionary<string, object> { { by == "id" ? "gone" : "goneUser", value } });
        }
    }

    // ---------------------------------------------------------------- chat overlay
    // Twitch chat on top of the game, for people who play and stream on one PC. Windows is asked to leave the window out of
    // every screen capture, and it is only ever shown after Windows has confirmed that. A capture card sees the finished
    // picture, so this is refused when the streaming app runs on another PC. Clicks go through it to the game.
    static class Overlay
    {
        [StructLayout(LayoutKind.Sequential)] struct Pt { public int X, Y; public Pt(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Screens { public int Size; public Box All, Work; public int Flags; }
        [StructLayout(LayoutKind.Sequential)] struct Glass { public int Flags; public bool On; public IntPtr Region; public bool Max; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how);
        [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint how);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr how);
        [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box b);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int what);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int what, int value);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Pt p, int nearest);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref Screens i);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, int mods, int key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
        [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref Glass g);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int how);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        const uint LeaveOut = 0x11; // WDA_EXCLUDEFROMCAPTURE, Windows 10 version 2004 and newer
        const string CantHide = "This Windows can't hide the chat from your stream, so it stays off. It needs Windows 10 version 2004 or newer.";
        static readonly object one = new object();
        static readonly string[] Corners = { "tl", "tr", "bl", "br" }, Sizes = { "small", "medium", "large" }, Backs = { "none", "light", "dark" };
        static readonly int[] Fades = { 0, 15, 30, 60 };
        static volatile bool on, moving, used, shown, place, started;
        static volatile string corner = "tl", size = "medium", back = "light", trouble = "", keyTrouble = "";
        static volatile int fade = 30, key, looks; // key: 0 is none, else 8 to 10 for Ctrl+Shift+F8 to F10
        static int x, y, w, h; static bool put; // where it was last, in pixels
        static Pane pane;

        public static bool On { get { return on; } }

        // The streaming app is on another PC, so the picture most likely gets there through a capture card.
        static bool Apart
        {
            get { string host = Settings.Obs ? Settings.ObsHost : Settings.StreamHost; return host.Length > 0 && !host.StartsWith("127.") && !host.StartsWith("localhost") && !host.StartsWith("[::1]"); }
        }

        public static void Load(Dictionary<string, object> d)
        {
            if (d == null) return;
            used = true; Take(d); object v;
            if (d.TryGetValue("on", out v) && v is bool) on = (bool)v;
            object a, b, c, e;
            if (d.TryGetValue("x", out a) && d.TryGetValue("y", out b) && d.TryGetValue("w", out c) && d.TryGetValue("h", out e) && a is int && b is int && c is int && e is int) { x = (int)a; y = (int)b; w = (int)c; h = (int)e; put = true; }
            if (d.TryGetValue("corner", out v) && v as string == "" && put) corner = "";
        }

        public static Dictionary<string, object> Keep() // what goes in the settings file; null when it was never used
        {
            if (!used) return null;
            var d = new Dictionary<string, object> { { "on", on }, { "corner", corner }, { "size", size }, { "back", back }, { "fade", fade }, { "key", key } };
            if (put) { d["x"] = x; d["y"] = y; d["w"] = w; d["h"] = h; }
            return d;
        }

        static void Take(Dictionary<string, object> d)
        {
            object v;
            if (d.TryGetValue("corner", out v) && Array.IndexOf(Corners, v as string) >= 0) { corner = (string)v; place = true; }
            if (d.TryGetValue("size", out v) && Array.IndexOf(Sizes, v as string) >= 0) size = (string)v;
            if (d.TryGetValue("back", out v) && Array.IndexOf(Backs, v as string) >= 0) back = (string)v;
            if (d.TryGetValue("fade", out v) && v is int && Array.IndexOf(Fades, (int)v) >= 0) fade = (int)v;
            if (d.TryGetValue("key", out v) && v is int && ((int)v == 0 || (int)v >= 8 && (int)v <= 10)) { key = (int)v; keyTrouble = ""; }
            looks++;
        }

        public static void Start() { Publish(); if (on || key > 0) Open(); }

        static void Open()
        {
            lock (one) { if (started) return; started = true; }
            var t = new Thread(Run) { IsBackground = true, Name = "overlay" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        static void Publish()
        {
            Hub.SetOverlay(new Dictionary<string, object> { { "on", on }, { "moving", moving }, { "corner", corner }, { "size", size }, { "back", back }, { "fade", fade }, { "key", key }, { "trouble", trouble }, { "keyTrouble", keyTrouble } });
        }

        // From the page. Gives the reason when it can't be shown.
        public static string Change(Dictionary<string, object> d)
        {
            object v; string no = "";
            lock (one)
            {
                used = true; Take(d);
                if (d.TryGetValue("on", out v) && v is bool)
                {
                    trouble = "";
                    if (!(bool)v) { on = false; moving = false; }
                    else if (Apart) no = "Your streaming app runs on another PC, so viewers would see this chat. It only works when you play and stream on the same PC.";
                    else if (!Chat.Named) no = "Enter your Twitch channel first.";
                    else on = true;
                }
                if (d.TryGetValue("move", out v) && v is bool) moving = (bool)v && on;
            }
            if (on || key > 0) Open();
            Chat.Wake();
            for (int i = 0; i < 40 && no.Length == 0 && trouble.Length == 0 && (on && !shown || !on && shown); i++) Thread.Sleep(100); // the window's own thread shows it, or finds out that it can't
            if (no.Length == 0 && on && !shown) { on = false; no = "The chat couldn't be shown on this PC."; }
            if (no.Length == 0) no = trouble;
            Settings.Save(); Publish(); return no;
        }

        static void Run()
        {
            try
            {
                try { SetThreadDpiAwarenessContext((IntPtr)(-4)); } catch (EntryPointNotFoundException) { } // sharp text on scaled screens
                pane = new Pane();
                pane.CreateHandle(new CreateParams { Caption = "Desk Mixer chat", Style = unchecked((int)0x80000000), ExStyle = 0x80000 | 0x20 | 0x08000000 | 0x80 | 8, X = 0, Y = 0, Width = 1, Height = 1 }); // see-through, clicks pass, never takes the focus, not in Alt+Tab, on top
                // See-through by way of the desktop's own drawing. The usual way (UpdateLayeredWindow) looks the same, but Windows won't leave such a window out of captures.
                SetLayeredWindowAttributes(pane.Handle, 0, 255, 2);
                var glass = new Glass { Flags = 3, On = true, Region = CreateRectRgn(0, 0, -1, -1) }; DwmEnableBlurBehindWindow(pane.Handle, ref glass); DeleteObject(glass.Region);
                using (var timer = new System.Windows.Forms.Timer { Interval = 100 }) { timer.Tick += delegate { Tick(); }; timer.Start(); Tick(); Application.Run(); }
            }
            catch (Exception e) { Program.Log("overlay", e); trouble = "The chat couldn't be shown on this PC."; on = false; shown = false; Publish(); }
        }

        static bool Hidden() // Windows says that captures leave it out
        {
            uint how; IntPtr me = pane.Handle;
            if (GetWindowDisplayAffinity(me, out how) && how == LeaveOut) return true;
            SetWindowDisplayAffinity(me, LeaveOut);
            return GetWindowDisplayAffinity(me, out how) && how == LeaveOut;
        }

        static int registered, beat; static bool loose; static string drawn = "";
        static void Tick()
        {
            try
            {
                IntPtr me = pane.Handle;
                if (key != registered)
                {
                    if (registered > 0) UnregisterHotKey(me, 1);
                    registered = key;
                    if (key > 0 && !RegisterHotKey(me, 1, 0x4000 | 2 | 4, 0x6F + key)) { keyTrouble = "Another app already uses that shortcut."; Publish(); }
                }
                bool want = on && !Apart;
                if (want && !Hidden()) { ShowWindow(me, 0); shown = false; on = want = false; trouble = CantHide; Settings.Save(); Publish(); }
                if (!want)
                {
                    if (shown) { ShowWindow(me, 0); shown = false; }
                    if (on) { on = false; trouble = "Your streaming app is on another PC now, so the chat is off. Viewers would see it."; Settings.Save(); Publish(); }
                    if (moving) { moving = false; Publish(); }
                    return;
                }
                if (loose != moving) { loose = moving; int style = GetWindowLong(me, -20); SetWindowLong(me, -20, loose ? style & ~0x20 : style | 0x20); drawn = ""; }
                if (!shown || place) { place = false; Place(); drawn = ""; }
                if (!shown) { since = Environment.TickCount; ShowWindow(me, 4); }
                Draw(); shown = true;
                if (++beat % 10 == 0) SetWindowPos(me, (IntPtr)(-1), 0, 0, 0, 0, 1 | 2 | 0x10); // some games put themselves on top again
            }
            catch (Exception e) { Program.Log("overlay", e); }
        }

        static float Scale() { try { int dpi = GetDpiForWindow(pane.Handle); return dpi > 0 ? dpi / 96f : 1; } catch (EntryPointNotFoundException) { return 1; } }

        static void Place()
        {
            var i = new Screens { Size = Marshal.SizeOf(typeof(Screens)) };
            GetMonitorInfo(MonitorFromPoint(put ? new Pt(x + w / 2, y + h / 2) : new Pt(0, 0), put ? 2 : 1), ref i);
            Box s = i.All; SetWindowPos(pane.Handle, IntPtr.Zero, s.L, s.T, 1, 1, 4 | 0x10); // on that screen first, for its scaling
            float k = Scale(); int gap = (int)(24 * k), sw = s.R - s.L, sh = s.B - s.T;
            if (!put) { w = (int)(360 * k); h = (int)(sh * .42); }
            w = Math.Max((int)(200 * k), Math.Min(w, sw)); h = Math.Max((int)(110 * k), Math.Min(h, sh));
            if (corner.Length == 2) { x = corner[1] == 'l' ? s.L + gap : s.R - gap - w; y = corner[0] == 't' ? s.T + gap : s.B - gap - h; }
            x = Math.Max(s.L, Math.Min(x, s.R - w)); y = Math.Max(s.T, Math.Min(y, s.B - h)); put = true;
            SetWindowPos(pane.Handle, IntPtr.Zero, x, y, w, h, 4 | 0x10);
        }

        static void Dropped() // it was dragged or resized
        {
            Box b; if (!moving || !GetWindowRect(pane.Handle, out b)) return;
            x = b.L; y = b.T; w = b.R - b.L; h = b.B - b.T; put = true; corner = ""; place = true; Settings.Save(); Publish();
        }

        class Pane : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x84) // what is under the pointer: while it is being moved, a title bar with a corner to pull
                {
                    if (!moving) { m.Result = (IntPtr)(-1); return; }
                    Box b; GetWindowRect(Handle, out b); long at = m.LParam.ToInt64(); int grip = (int)(28 * Scale());
                    m.Result = (IntPtr)((short)at > b.R - grip && (short)(at >> 16) > b.B - grip ? 17 : 2); return;
                }
                if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; } // nothing is painted behind the picture
                if (m.Msg == 0xF) drawn = "";
                if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } // never takes the focus from the game
                if (m.Msg == 0xA3) { moving = false; Publish(); return; } // double-click: done
                if (m.Msg == 0x24) { base.WndProc(ref m); float k = Scale(); Marshal.WriteInt32(m.LParam, 24, (int)(200 * k)); Marshal.WriteInt32(m.LParam, 28, (int)(110 * k)); return; }
                if (m.Msg == 0x312) { if (on) on = false; else if (!Apart && Chat.Named) { trouble = ""; on = true; Chat.Wake(); } Tick(); Settings.Save(); Publish(); return; }
                base.WndProc(ref m);
                if (m.Msg == 0x232) Dropped();
                else if (m.Msg == 0x5 && moving) { drawn = ""; Draw(); }
                else if (m.Msg == 0x7E) place = true;
            }
        }

        // ---- the picture
        class Line { public string Name = "", Role = "", Text = ""; public Color Colour; public float Alpha = 1; }
        class Bit { public string Text; public Font Font; public Color Colour; public float X; public int Row; }
        static readonly Dictionary<int, int> seen = new Dictionary<int, int>(); // when each message came in
        static int since;
        static readonly string[,] Samples = { { "novabyte", "#f2c94c", "this is where your chat goes" }, { "tidepool", "#4fd1c5", "drag it where you want it" }, { "lunar_lynx", "#f2994a", "viewers can't see this" } };

        static Color Tint(string hex) // light enough to read on a dark picture, like on the page
        {
            int n; if (hex == null || hex.Length != 7 || !int.TryParse(hex.Substring(1), NumberStyles.HexNumber, null, out n)) n = 0xb98cff;
            double lit = ((n >> 16 & 255) * .3 + (n >> 8 & 255) * .59 + (n & 255) * .11) / 255, keep = lit < .35 ? .35 + lit * .75 : .62; // dark names need more
            Func<int, int> up = delegate(int c) { return (int)(c * keep + 255 * (1 - keep)); };
            return Color.FromArgb(up(n >> 16 & 255), up(n >> 8 & 255), up(n & 255));
        }
        static string Of(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) ? v as string ?? "" : ""; }

        static List<Line> Lines() // newest first
        {
            int now = Environment.TickCount; var list = new List<Line>(); var still = new HashSet<int>();
            var all = Chat.Copy(); string status = Chat.Status;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var d = all[i].Value as Dictionary<string, object>; if (d == null || !d.ContainsKey("text")) continue;
                still.Add(all[i].Key); int came; if (!seen.TryGetValue(all[i].Key, out came)) seen[all[i].Key] = came = now;
                float left = fade == 0 || moving ? 1 : fade - (now - came) / 1000f; if (left <= 0) continue;
                bool news = d.ContainsKey("event"); string role = Of(d, "role");
                list.Add(new Line { Name = news ? "" : Of(d, "name"), Role = role == "host" ? "Host" : role == "mod" ? "Mod" : role == "vip" ? "VIP" : "", Text = news ? Of(d, "event") + (Of(d, "text").Length > 0 ? " \u201c" + Of(d, "text") + "\u201d" : "") : Of(d, "text"),
                    Colour = news ? Color.FromArgb(200, 178, 255) : Tint(Of(d, "color")), Alpha = Math.Min(1, (float)Math.Ceiling(left * 5) / 5) });
            }
            if (seen.Count > 400) foreach (int old in new List<int>(seen.Keys)) if (!still.Contains(old)) seen.Remove(old);
            if (moving) for (int i = 0; i < 3 && list.Count < 3; i++) list.Add(new Line { Name = Samples[i, 0], Colour = Tint(Samples[i, 1]), Text = Samples[i, 2] });
            string say = moving ? "" : status == "missing" ? "Twitch has no chat with that name. Change it in Desk Mixer." : now - since < 6000 ? "Chat is on. Screen captures can't see it." : "";
            if (say.Length > 0) list.Insert(0, new Line { Text = say, Colour = Color.FromArgb(170, 235, 200) });
            return list;
        }

        static float Wide(Graphics g, string s, Font f, StringFormat how) { return g.MeasureString(s, f, PointF.Empty, how).Width; }

        static int Wrap(Graphics g, List<Bit> bits, string text, Font f, Color c, StringFormat how, float room, ref float at, int row)
        {
            foreach (Match word in Regex.Matches(text, @"\S+\s*|\s+"))
            {
                string s = word.Value; float wide = Wide(g, s.TrimEnd(), f, how);
                if (at > 0 && at + wide > room) { row++; at = 0; }
                while (wide > room && s.Length > 1) // one very long word, such as a link
                {
                    int n = s.Length; while (n > 1 && Wide(g, s.Substring(0, n), f, how) > room) n = Math.Max(1, Math.Min(n - 1, (int)(n * room / Wide(g, s.Substring(0, n), f, how)) + 1));
                    if (n < s.Length && n > 1 && char.IsHighSurrogate(s[n - 1])) n--;
                    bits.Add(new Bit { Text = s.Substring(0, n), Font = f, Colour = c, X = 0, Row = row++ }); s = s.Substring(n); wide = Wide(g, s.TrimEnd(), f, how);
                }
                if (s.Length == 0) continue;
                bits.Add(new Bit { Text = s, Font = f, Colour = c, X = at, Row = row }); at += Wide(g, s, f, how);
            }
            return row;
        }

        static void Draw()
        {
            var lines = Lines(); Box b; if (!GetWindowRect(pane.Handle, out b)) return;
            int W = b.R - b.L, H = b.B - b.T; if (W < 8 || H < 8) return;
            var sign = new StringBuilder(W + "," + H + "," + looks + "," + moving); foreach (Line l in lines) sign.Append('|').Append(l.Name).Append(':').Append(l.Text).Append(l.Alpha);
            if (sign.ToString() == drawn) return;
            float k = Scale(), px = (size == "small" ? 15 : size == "large" ? 23 : 18) * k, pad = 10 * k;
            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (var plain = new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var bold = new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var how = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    float tall = (float)Math.Ceiling(px * 1.32f), gap = 5 * k, top = pad, bottom = H - pad; Color ink = Color.FromArgb(244, 246, 248);
                    if (moving) top += tall * 2;
                    // work out which messages fit, from the newest up
                    var fit = new List<KeyValuePair<Line, List<Bit>>>(); var rows = new List<int>(); float used = 0;
                    foreach (Line l in lines)
                    {
                        var bits = new List<Bit>(); float at = 0; int row = 0;
                        if (l.Role.Length > 0) row = Wrap(g, bits, l.Role + " ", plain, Color.FromArgb(190, 200, 210), how, W - 2 * pad, ref at, row);
                        if (l.Name.Length > 0) { row = Wrap(g, bits, l.Name, bold, l.Colour, how, W - 2 * pad, ref at, row); row = Wrap(g, bits, ": ", plain, ink, how, W - 2 * pad, ref at, row); }
                        row = Wrap(g, bits, l.Text, plain, l.Name.Length > 0 ? ink : l.Colour, how, W - 2 * pad, ref at, row);
                        float need = (row + 1) * tall + (fit.Count > 0 ? gap : 0);
                        if (used + need > bottom - top) { if (fit.Count > 0) break; } // the newest always shows, even when it is too long
                        used += need; fit.Add(new KeyValuePair<Line, List<Bit>>(l, bits)); rows.Add(row + 1);
                    }
                    // chat in a top corner starts at the top, otherwise it sits at the bottom
                    float end = corner.StartsWith("t") && !moving ? Math.Min(bottom, top + used) : bottom;
                    float strongest = 0; foreach (var f in fit) strongest = Math.Max(strongest, f.Key.Alpha);
                    int shade = moving ? 150 : (int)((back == "dark" ? 200 : back == "light" ? 115 : 0) * strongest);
                    if (shade > 0)
                        using (var fill = new SolidBrush(Color.FromArgb(shade, 12, 14, 17)))
                        using (var shape = Round(moving ? new RectangleF(1, 1, W - 2, H - 2) : new RectangleF(0, Math.Max(0, end - used - pad), W, Math.Min(H, used + 2 * pad)), 12 * k))
                        {
                            g.FillPath(fill, shape);
                            if (moving) using (var pen = new Pen(Color.FromArgb(230, 255, 179, 71), 2 * k)) { pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash; g.DrawPath(pen, shape); }
                        }
                    if (moving)
                    {
                        using (var small = new Font("Segoe UI", 14 * k, FontStyle.Bold, GraphicsUnit.Pixel)) using (var amber = new SolidBrush(Color.FromArgb(255, 200, 120))) g.DrawString("Drag to move. Pull the corner to resize. Double-click when done.", small, amber, new RectangleF(pad, pad * .8f, W - 2 * pad, tall * 2));
                        using (var pen = new Pen(Color.FromArgb(255, 200, 120), 2 * k)) for (int n = 1; n <= 3; n++) g.DrawLine(pen, W - 6 * k - n * 6 * k, H - 7 * k, W - 7 * k, H - 6 * k - n * 6 * k);
                    }
                    for (int n = 0; n < fit.Count; n++)
                    {
                        float start = end - rows[n] * tall; if (start < 0 && n == 0) start = 0; int a = (int)(255 * fit[n].Key.Alpha);
                        using (var dark = new SolidBrush(Color.FromArgb(back == "none" ? a * 3 / 4 : a / 2, 0, 0, 0)))
                            foreach (Bit bit in fit[n].Value)
                            {
                                float tx = pad + bit.X, ty = start + bit.Row * tall, o = Math.Max(1, k);
                                if (back == "none") { g.DrawString(bit.Text, bit.Font, dark, tx - o, ty, how); g.DrawString(bit.Text, bit.Font, dark, tx, ty - o, how); g.DrawString(bit.Text, bit.Font, dark, tx + o, ty, how); }
                                g.DrawString(bit.Text, bit.Font, dark, tx + o, ty + o, how);
                                using (var pen = new SolidBrush(Color.FromArgb(a, bit.Colour))) g.DrawString(bit.Text, bit.Font, pen, tx, ty, how);
                            }
                        end = start - gap;
                    }
                }
                IntPtr to = GetDC(pane.Handle), dc = CreateCompatibleDC(to), pic = bmp.GetHbitmap(Color.FromArgb(0)), was = SelectObject(dc, pic);
                try { if (BitBlt(to, 0, 0, W, H, dc, 0, 0, 0xCC0020)) drawn = sign.ToString(); }
                finally { SelectObject(dc, was); DeleteObject(pic); DeleteDC(dc); ReleaseDC(pane.Handle, to); }
            }
        }

        static System.Drawing.Drawing2D.GraphicsPath Round(RectangleF r, float n)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath(); n = Math.Min(2 * n, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, n, n, 180, 90); p.AddArc(r.Right - n, r.Y, n, n, 270, 90); p.AddArc(r.Right - n, r.Bottom - n, n, n, 0, 90); p.AddArc(r.X, r.Bottom - n, n, n, 90, 90); p.CloseFigure(); return p;
        }
    }

    // ---------------------------------------------------------------- music: what is playing, and play, pause and skip
    // Uses the same Windows feature as the media keys, so it works with Spotify, browsers and most players. That feature
    // came with Windows 10 version 1809 and is looked up while running, so older PCs simply go without it.
    static class Music
    {
        static readonly string[] Players = { "spotify", "music", "tidal", "deezer", "itunes", "foobar", "winamp", "vlc", "aimp", "pandora", "qobuz", "mediamonkey", "plex" };
        static readonly object one = new object();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static Type managerType; static MethodInfo asTask; static object manager;
        static volatile object chosen; // the player on this PC
        static volatile Dictionary<string, object> here, there; // what plays on this PC, and on the PC that runs Streamlabs
        static volatile bool remote;

        public static void Start()
        {
            var t = new Thread(Loop) { IsBackground = true, Name = "music" };
            t.SetApartmentState(ApartmentState.MTA); t.Start();
        }

        public static void There(object state) { there = state as Dictionary<string, object>; Publish(); }

        static object Wait(object operation, Type result)
        {
            var task = (System.Threading.Tasks.Task)asTask.MakeGenericMethod(result).Invoke(null, new[] { operation });
            if (!task.Wait(3000)) throw new TimeoutException("Windows didn't answer about the music");
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
        static object Ask(object o, string method) { return o.GetType().GetMethod(method, Type.EmptyTypes).Invoke(o, null); }
        static object Prop(object o, string name) { return o == null ? null : o.GetType().GetProperty(name).GetValue(o, null); }

        static bool Load()
        {
            managerType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime", false);
            if (managerType == null) return false;
            Type more = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089").GetType("System.WindowsRuntimeSystemExtensions");
            foreach (MethodInfo m in more.GetMethods())
                if (m.Name == "AsTask" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1") asTask = m;
            return asTask != null;
        }

        static void Loop()
        {
            bool able = false;
            try { able = Load(); } catch (Exception e) { Program.Log("music", e); }
            if (!able) { Publish(); return; }
            while (true)
            {
                int clients; lock (Hub.Sync) clients = Hub.Clients;
                if (clients > 0)
                    try { Look(); }
                    catch (Exception e) { Program.Log("music", e.GetBaseException()); manager = null; chosen = null; here = null; }
                Publish();
                wake.WaitOne(1000);
            }
        }

        static void Look()
        {
            if (manager == null) manager = Wait(managerType.GetMethod("RequestAsync").Invoke(null, null), managerType);
            object pick = null, current = Ask(manager, "GetCurrentSession"); int best = -1;
            string currentId = Prop(current, "SourceAppUserModelId") as string;
            foreach (object s in (System.Collections.IEnumerable)Ask(manager, "GetSessions"))
            {
                string id = Prop(s, "SourceAppUserModelId") as string ?? "";
                int score = (Playing(s) ? 4 : 0) + (IsPlayer(id) ? 2 : 0) + (id == currentId ? 1 : 0);
                if (score > best) { best = score; pick = s; }
            }
            chosen = pick;
            if (pick == null) { here = null; return; }
            string from = Prop(pick, "SourceAppUserModelId") as string ?? "";
            Type sessionType = pick.GetType(); MethodInfo read = sessionType.GetMethod("TryGetMediaPropertiesAsync");
            object song = Wait(read.Invoke(pick, null), read.ReturnType.GetGenericArguments()[0]);
            here = new Dictionary<string, object> { { "status", "on" }, { "playing", Playing(pick) }, { "title", Prop(song, "Title") as string ?? "" }, { "artist", Prop(song, "Artist") as string ?? "" }, { "player", Name(from) }, { "music", IsPlayer(from) } };
        }

        static bool Playing(object s) { return Prop(Ask(s, "GetPlaybackInfo"), "PlaybackStatus").ToString() == "Playing"; }
        static bool IsPlayer(string id) { id = id.ToLowerInvariant(); return Array.Exists(Players, delegate(string p) { return id.Contains(p); }); }

        static string Name(string id) // "Spotify.exe", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Chrome"
        {
            int i = id.LastIndexOf('!'); if (i >= 0 && !id.EndsWith("!App", StringComparison.OrdinalIgnoreCase)) id = id.Substring(i + 1); else if (i >= 0) { id = id.Substring(0, i); i = id.IndexOf('_'); if (i > 0) id = id.Substring(0, i); id = id.Substring(id.LastIndexOf('.') + 1); }
            if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = id.Substring(0, id.Length - 4);
            if (id.Contains("ZuneMusic")) return "Media Player"; if (id.StartsWith("AppleMusic")) return "Apple Music";
            return id.Length == 0 || id.Length > 24 ? "" : char.ToUpper(id[0]) + id.Substring(1);
        }

        static int Score(Dictionary<string, object> d)
        {
            object v; if (d == null || !d.TryGetValue("status", out v) || v as string != "on") return -1;
            return (d.TryGetValue("playing", out v) && v is bool && (bool)v ? 2 : 0) + (d.TryGetValue("music", out v) && v is bool && (bool)v ? 1 : 0);
        }

        static void Publish()
        {
            Dictionary<string, object> a = here, b = there; int x = Score(a), y = Score(b);
            remote = y > x || y == x && y >= 0 && remote;
            Hub.SetMusic((remote ? b : a) ?? new Dictionary<string, object> { { "status", "off" } });
        }

        public static string Press(string what) // "toggle", "next" or "back"
        {
            if (what != "toggle" && what != "next" && what != "back") return "Not a music button.";
            if (remote) return MicLink.Post("/api/music", "{\"do\":\"" + what + "\"}") ? "" : "Can't reach the PC that is playing.";
            object s = chosen; if (s == null) return "Nothing is playing.";
            object done = null; Exception trouble = null;
            var t = new Thread(delegate()
            {
                try { lock (one) done = Wait(Ask(s, what == "toggle" ? "TryTogglePlayPauseAsync" : what == "next" ? "TrySkipNextAsync" : "TrySkipPreviousAsync"), typeof(bool)); }
                catch (Exception e) { trouble = e; }
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join(4000); wake.Set();
            if (trouble != null) Program.Log("music", trouble.GetBaseException());
            return done is bool && (bool)done ? "" : "The player didn't respond.";
        }
    }

    // ---------------------------------------------------------------- channel levels from the PC that runs Streamlabs
    // Streamlabs doesn't share its levels, so the Desk Mixer on that PC is asked instead. It is signed
    // in to with the link from its "Phone or iPad" box, and only the levels it works out for Streamlabs' channels are used.
    static class MicLink
    {
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static volatile Dictionary<string, int> heard = new Dictionary<string, int>(); // by channel
        static volatile TcpClient link;
        public static volatile string Status = "";

        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "mic level" }.Start(); }

        public static bool Read(string text, out Uri address)
        {
            if (!Uri.TryCreate(text, UriKind.Absolute, out address) || address.Scheme != "http" || address.Fragment.Length != 33) return false;
            for (int i = 1; i < 33; i++) if (!Uri.IsHexDigit(address.Fragment[i])) return false;
            return true;
        }

        public static void Reconnect()
        {
            Status = Settings.MicLink.Length > 0 ? "connecting" : "";
            TcpClient c = link; if (c != null) c.Close();
            wake.Set();
        }

        // Both PCs talk to the same Streamlabs, so a channel has the same id on each.
        public static void AddTo(Dictionary<string, float> peaks)
        {
            Dictionary<string, int> now = heard;
            foreach (Dictionary<string, object> source in Streamlabs.Sources)
            {
                int level;
                if (now.TryGetValue((string)source["id"], out level)) peaks[(string)source["id"]] = level / 1000f;
            }
        }

        static void Loop()
        {
            while (true)
            {
                int clients; lock (Hub.Sync) clients = Hub.Clients;
                Uri address;
                if (clients == 0 || Settings.Obs || Settings.StreamHost.Length == 0 || !Read(Settings.MicLink, out address)) { wake.WaitOne(500); continue; }
                string problem = "off";
                try { problem = Listen(address); }
                catch (IOException) { }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
                catch (Exception e) { Program.Log("mic level", e); }
                heard = new Dictionary<string, int>(); link = null; Music.There(null);
                if (Settings.MicLink.Length == 0) continue;
                Status = problem;
                wake.WaitOne(problem == "denied" ? 15000 : 2000);
            }
        }

        public static bool Post(string path, string json)
        {
            Uri a; if (!Read(Settings.MicLink, out a)) return false;
            try
            {
                var ask = (HttpWebRequest)WebRequest.Create("http://" + a.Authority + path);
                ask.Method = "POST"; ask.Proxy = null; ask.Timeout = ask.ReadWriteTimeout = 5000; ask.AllowAutoRedirect = false; ask.ServicePoint.Expect100Continue = false;
                ask.Headers["Cookie"] = "deskmixer=" + a.Fragment.Substring(1); ask.Headers["X-Desk-Mixer"] = "1"; ask.ContentType = "application/json";
                byte[] body = Encoding.UTF8.GetBytes(json); ask.ContentLength = body.Length;
                using (Stream s = ask.GetRequestStream()) s.Write(body, 0, body.Length);
                using (var r = (HttpWebResponse)ask.GetResponse()) return r.StatusCode == HttpStatusCode.OK;
            }
            catch (WebException e) { if (e.Response != null) e.Response.Close(); return false; }
        }

        static string Listen(Uri address)
        {
            using (var c = new TcpClient())
            {
                link = c;
                IAsyncResult dialing = c.BeginConnect(address.Host, address.Port, null, null);
                if (!dialing.AsyncWaitHandle.WaitOne(4000)) return "off";
                c.EndConnect(dialing);
                c.ReceiveTimeout = 8000; c.SendTimeout = 4000; // it pings every 5 seconds when quiet
                Stream s = c.GetStream();
                byte[] ask = Encoding.ASCII.GetBytes("GET /api/events HTTP/1.1\r\nHost: " + address.Authority + "\r\nCookie: deskmixer=" + address.Fragment.Substring(1) + "\r\n\r\n");
                s.Write(ask, 0, ask.Length);
                using (var r = new StreamReader(s, new UTF8Encoding(false)))
                {
                    string line = r.ReadLine(), kind = "";
                    if (line != null && line.Contains(" 403 ")) return "denied";
                    if (line == null || !line.Contains(" 200 ")) return "off";
                    while ((line = r.ReadLine()) != null)
                    {
                        int clients; lock (Hub.Sync) clients = Hub.Clients;
                        if (clients == 0 || Settings.Obs || address.OriginalString != Settings.MicLink) break;
                        if (line.StartsWith("event: ")) { kind = line.Substring(7); continue; }
                        if (!line.StartsWith("data: ") || kind == "ping") continue;
                        var data = Hub.Json.DeserializeObject(line.Substring(6)) as Dictionary<string, object>;
                        if (data == null) continue;
                        if (kind == "state") { object song; Status = "on"; Music.There(data.TryGetValue("music", out song) ? song : null); }
                        else if (kind == "meters")
                        {
                            var now = new Dictionary<string, int>();
                            foreach (var m in data) if (m.Value is int) now[m.Key] = (int)m.Value;
                            heard = now;
                        }
                    }
                }
                return "off";
            }
        }
    }

    // ---------------------------------------------------------------- Discord mute and deafen
    // Talks to the Discord app on this PC through its local pipe, signed in as an application
    // the user registered themselves. Discord undoes a mute set this way when the connection
    // ends, so once set up the connection stays open for as long as Desk Mixer runs.
    static class Discord
    {
        const string TokenUrl = "https://discord.com/api/oauth2/token";
        const string Redirect = "http://localhost:8770";

        class Trouble : Exception { public Trouble(string m) : base(m) { } }
        class Reply { public readonly ManualResetEvent Done = new ManualResetEvent(false); public Dictionary<string, object> Message; }

        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly object sync = new object();
        static readonly Queue<Dictionary<string, object>> changes = new Queue<Dictionary<string, object>>();
        static readonly Dictionary<string, Reply> waiting = new Dictionary<string, Reply>();
        static NamedPipeClientStream pipe;
        static ManualResetEvent ready;
        static string closed;
        static volatile bool on, stale, approve, restart;
        static bool mute, deaf;

        public static void Start() { new Thread(Loop) { IsBackground = true, Name = "discord" }.Start(); }

        public static void Setup(string id, string secret)
        {
            lock (Settings.Discord)
            {
                if (Settings.Discord.Id != id || secret.Length > 0) Settings.Discord.Access = Settings.Discord.Refresh = "";
                Settings.Discord.Id = id;
                if (secret.Length > 0 || id.Length == 0) Settings.Discord.Secret = secret;
            }
            Settings.Save();
            approve = id.Length > 0; restart = true;
            NamedPipeClientStream p = pipe; if (p != null) try { p.Dispose(); } catch { }
            wake.Set();
        }

        public static bool Change(bool? setMute, bool? setDeaf)
        {
            if (!on) return false;
            var a = new Dictionary<string, object>();
            if (setMute.HasValue) { a["mute"] = setMute.Value; if (!setMute.Value) a["deaf"] = false; } // like Discord: unmuting also undeafens
            if (setDeaf.HasValue) a["deaf"] = setDeaf.Value;
            lock (sync) changes.Enqueue(a);
            wake.Set();
            return true;
        }

        static void Publish(string status, string text = null)
        {
            on = status == "on";
            var d = new Dictionary<string, object> { { "status", status }, { "app", Settings.Discord.Id } };
            if (text != null) d["text"] = text;
            if (on) { d["mute"] = mute; d["deaf"] = deaf; }
            Hub.SetDiscord(d);
        }

        static void Loop()
        {
            while (true)
            {
                restart = false;
                if (Settings.Discord.Id.Length == 0) { Publish("setup"); wake.WaitOne(); continue; }
                if (!Open()) { Publish("off"); wake.WaitOne(3000); continue; }
                bool worked = false; string problem = null;
                try { Publish("connecting"); Session(ref worked); }
                catch (Trouble t) { problem = t.Message; }
                catch (IOException) { }
                catch (ObjectDisposedException) { }
                catch (Exception e) { Program.Log("discord", e); }
                try { pipe.Dispose(); } catch { }
                lock (sync) { changes.Clear(); waiting.Clear(); }
                if (restart) continue;
                if (problem != null) { approve = false; Publish("error", problem); while (!restart) wake.WaitOne(); continue; } // needs the user
                Publish("off");
                wake.WaitOne(worked ? 4000 : 35000); // Discord allows two connections a minute
            }
        }

        static bool Open()
        {
            for (int i = 0; i < 10; i++)
            {
                var p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                try { p.Connect(30); pipe = p; return true; }
                catch { p.Dispose(); }
            }
            return false;
        }

        static void Session(ref bool worked)
        {
            closed = null; ready = new ManualResetEvent(false); stale = false;
            NamedPipeClientStream p = pipe;
            var reader = new Thread(delegate() { Read(p); }) { IsBackground = true };
            reader.Start();
            Write(0, new Dictionary<string, object> { { "v", 1 }, { "client_id", Settings.Discord.Id } });
            ready.WaitOne(15000);
            if (closed != null) throw new Trouble("Discord didn't accept the Client ID. (" + closed + ")");
            if (!reader.IsAlive) throw new IOException();

            if (approve || Settings.Discord.Access.Length == 0)
            {
                if (!approve) throw new Trouble("Discord needs your approval again. Choose Set up, then Connect.");
                Publish("approve"); approve = false;
                Dictionary<string, object> answer = Ask("AUTHORIZE", new Dictionary<string, object> {
                    { "client_id", Settings.Discord.Id }, { "scopes", new[] { "rpc", "rpc.voice.read", "rpc.voice.write" } } }, null, 180000);
                string code = Get(Get(answer, "data"), "code") as string;
                if (code == null) throw new Trouble("Discord didn't approve the connection. (" + Said(answer) + ")");
                Token("authorization_code", "code", code);
            }
            else if (DateTime.UtcNow.Ticks > Settings.Discord.Expires) Token("refresh_token", "refresh_token", Settings.Discord.Refresh);

            var login = Ask("AUTHENTICATE", new Dictionary<string, object> { { "access_token", Settings.Discord.Access } }, null, 20000);
            if (Failed(login))
            {
                Token("refresh_token", "refresh_token", Settings.Discord.Refresh);
                login = Ask("AUTHENTICATE", new Dictionary<string, object> { { "access_token", Settings.Discord.Access } }, null, 20000);
                if (Failed(login)) throw new Trouble("Discord didn't accept the sign-in. Choose Set up, then Connect. (" + Said(login) + ")");
            }
            Take(Check(Ask("GET_VOICE_SETTINGS", new Dictionary<string, object>(), null, 20000)));
            Ask("SUBSCRIBE", new Dictionary<string, object>(), "VOICE_SETTINGS_UPDATE", 20000);
            worked = true;

            for (int quiet = 0; reader.IsAlive && !restart; quiet++)
            {
                while (true)
                {
                    Dictionary<string, object> c;
                    lock (sync) { if (changes.Count == 0) break; c = changes.Dequeue(); }
                    var done = Ask("SET_VOICE_SETTINGS", c, null, 10000);
                    if (Failed(done)) Program.Log("discord", new Exception(Said(done)));
                    stale = true;
                }
                if (stale || quiet % 5 == 0) { stale = false; Take(Check(Ask("GET_VOICE_SETTINGS", new Dictionary<string, object>(), null, 10000))); }
                wake.WaitOne(1000);
            }
        }

        static void Take(object data)
        {
            object m = Get(data, "mute"), d = Get(data, "deaf");
            if (m is bool) mute = (bool)m;
            if (d is bool) deaf = (bool)d;
            Publish("on");
        }

        static object Get(object o, string key)
        {
            var d = o as Dictionary<string, object>; object v;
            return d != null && d.TryGetValue(key, out v) ? v : null;
        }
        static bool Failed(object reply) { return Get(reply, "evt") as string == "ERROR"; }
        static string Said(object reply) { return Get(Get(reply, "data"), "message") as string ?? "no reason given"; }
        static object Check(object reply) { if (Failed(reply)) throw new Trouble("Discord wouldn't share your voice settings. (" + Said(reply) + ")"); return Get(reply, "data"); }

        static Dictionary<string, object> Ask(string cmd, object args, string evt, int wait)
        {
            string nonce = Guid.NewGuid().ToString();
            var reply = new Reply();
            lock (sync) waiting[nonce] = reply;
            var message = new Dictionary<string, object> { { "cmd", cmd }, { "args", args }, { "nonce", nonce } };
            if (evt != null) message["evt"] = evt;
            Write(1, message);
            bool got = reply.Done.WaitOne(wait);
            lock (sync) waiting.Remove(nonce);
            if (!got || reply.Message == null) throw new IOException("No answer from Discord");
            return reply.Message;
        }

        static void Write(int op, object message)
        {
            byte[] body = Encoding.UTF8.GetBytes(Hub.Json.Serialize(message)), frame = new byte[body.Length + 8];
            BitConverter.GetBytes(op).CopyTo(frame, 0); BitConverter.GetBytes(body.Length).CopyTo(frame, 4); body.CopyTo(frame, 8);
            Send(pipe, frame);
        }
        static void Send(NamedPipeClientStream p, byte[] frame) { lock (wake) { p.Write(frame, 0, frame.Length); p.Flush(); } }

        static byte[] Fill(Stream s, int n)
        {
            var b = new byte[n];
            for (int got = 0; got < n; ) { int k = s.Read(b, got, n - got); if (k <= 0) throw new IOException("Discord closed the connection"); got += k; }
            return b;
        }

        static void Read(NamedPipeClientStream p)
        {
            try
            {
                while (true)
                {
                    byte[] head = Fill(p, 8);
                    int op = BitConverter.ToInt32(head, 0), length = BitConverter.ToInt32(head, 4);
                    if (length < 0 || length > 8 * 1024 * 1024) return;
                    byte[] body = Fill(p, length);
                    if (op == 3) { var pong = new byte[length + 8]; head.CopyTo(pong, 0); pong[0] = 4; body.CopyTo(pong, 8); ThreadPool.QueueUserWorkItem(delegate { try { Send(p, pong); } catch { } }); continue; }
                    var m = Hub.Json.DeserializeObject(Encoding.UTF8.GetString(body)) as Dictionary<string, object>;
                    if (op == 2) { closed = Get(m, "message") as string ?? "closed"; return; }
                    string evt = Get(m, "evt") as string, nonce = Get(m, "nonce") as string;
                    if (evt == "READY") ready.Set();
                    else if (evt == "VOICE_SETTINGS_UPDATE" && nonce == null) { stale = true; wake.Set(); }
                    else if (nonce != null)
                        lock (sync) { Reply r; if (waiting.TryGetValue(nonce, out r)) { r.Message = m; r.Done.Set(); } }
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Program.Log("discord reply", e); }
            finally
            {
                ready.Set();
                lock (sync) foreach (Reply r in waiting.Values) r.Done.Set();
                wake.Set();
            }
        }

        static void Token(string grant, string field, string value)
        {
            if (string.IsNullOrEmpty(value)) throw new Trouble("Discord needs your approval again. Choose Set up, then Connect.");
            string form = "grant_type=" + grant + "&" + field + "=" + Uri.EscapeDataString(value) + "&client_id=" + Uri.EscapeDataString(Settings.Discord.Id) +
                "&client_secret=" + Uri.EscapeDataString(Settings.Discord.Secret) + (grant == "authorization_code" ? "&redirect_uri=" + Uri.EscapeDataString(Redirect) : "");
            string text;
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                using (var web = new WebClient())
                {
                    web.Headers["User-Agent"] = "DeskMixer (personal, 1.0)";
                    web.Headers["Content-Type"] = "application/x-www-form-urlencoded";
                    text = Encoding.UTF8.GetString(web.UploadData(TokenUrl, "POST", Encoding.ASCII.GetBytes(form)));
                }
            }
            catch (WebException e)
            {
                if (e.Response == null) throw new IOException("Could not reach discord.com", e);
                string why;
                using (var r = new StreamReader(e.Response.GetResponseStream())) why = r.ReadToEnd();
                if (why.Contains("invalid_client")) throw new Trouble("Discord didn't accept the Client Secret. Copy it again.");
                if (why.Contains("redirect_uri")) throw new Trouble("Discord doesn't know the redirect. On your app's OAuth2 page, add " + Redirect + " and save.");
                if (grant == "refresh_token") throw new Trouble("Discord needs your approval again. Choose Set up, then Connect.");
                throw new Trouble("Discord refused the sign-in. (" + (why.Length > 120 ? why.Substring(0, 120) : why) + ")");
            }
            var d = Hub.Json.DeserializeObject(text) as Dictionary<string, object>;
            string access = Get(d, "access_token") as string;
            if (access == null) throw new Trouble("Discord sent an unexpected answer. Try again.");
            object seconds = Get(d, "expires_in");
            lock (Settings.Discord)
            {
                Settings.Discord.Access = access;
                Settings.Discord.Refresh = Get(d, "refresh_token") as string ?? Settings.Discord.Refresh;
                Settings.Discord.Expires = DateTime.UtcNow.AddSeconds(seconds is int ? (int)seconds - 3600 : 86400).Ticks;
            }
            Settings.Save();
        }
    }

    // ---------------------------------------------------------------- web server
    static class Web
    {
        public static int Port, PhonePort;
        static TcpListener phoneListener;
        static byte[] page;
        static readonly Dictionary<string, byte[]> icons = new Dictionary<string, byte[]>();

        class Request
        {
            public string Method, Path, Query = "";
            public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string Body = "";
            public string Header(string n) { string v; return Headers.TryGetValue(n, out v) ? v : ""; }
        }

        public static bool Patient; // after an update the old version may need a moment to let go of its ports
        static TcpListener Bind(IPAddress address, int first, out int port)
        {
            int tries = Patient ? 20 : 0;
            for (port = first; ; port++)
                try
                {
                    var l = new TcpListener(address, port) { ExclusiveAddressUse = true };
                    l.Start(); return l;
                }
                catch (SocketException) { if (port == first && tries-- > 0) { Thread.Sleep(150); port--; continue; } if (port > first + 18) throw; port++; } // step by two: this PC even, phones odd
        }

        public static void Start()
        {
            using (var ms = new MemoryStream())
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("mixer.html")) { s.CopyTo(ms); page = ms.ToArray(); }
            Accept(Bind(IPAddress.Loopback, 8770, out Port), true);
            if (Settings.Phone) try { SetPhone(true); } catch (Exception e) { Program.Log("phone access", e); }
        }

        public static void SetPhone(bool on)
        {
            lock (icons)
            {
                if (on && phoneListener == null) { phoneListener = Bind(IPAddress.Any, 8771, out PhonePort); Accept(phoneListener, false); }
                if (!on && phoneListener != null) { phoneListener.Stop(); phoneListener = null; Settings.NewKey(); }
                Settings.Phone = on; Settings.Save();
            }
        }

        static void Accept(TcpListener listener, bool local)
        {
            new Thread(delegate()
            {
                while (true)
                {
                    TcpClient c;
                    try { c = listener.AcceptTcpClient(); }
                    catch { return; } // listener stopped
                    new Thread(delegate() { try { Serve(c, local); } catch (IOException) { } catch (ObjectDisposedException) { } catch (Exception e) { Program.Log("web", e); } finally { c.Close(); } }) { IsBackground = true }.Start();
                }
            }) { IsBackground = true }.Start();
        }

        static Request ReadRequest(Stream s)
        {
            var head = new List<byte>(1024);
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0 || head.Count > 16384) return null;
                head.Add((byte)b);
                int n = head.Count;
                if (n >= 4 && head[n - 1] == 10 && head[n - 2] == 13 && head[n - 3] == 10 && head[n - 4] == 13) break;
            }
            string[] lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] first = lines[0].Split(' ');
            if (first.Length < 3) return null;
            var r = new Request { Method = first[0], Path = first[1] };
            int q = r.Path.IndexOf('?');
            if (q >= 0) { r.Query = r.Path.Substring(q + 1); r.Path = r.Path.Substring(0, q); }
            for (int i = 1; i < lines.Length; i++)
            {
                int c = lines[i].IndexOf(':');
                if (c > 0) r.Headers[lines[i].Substring(0, c).Trim()] = lines[i].Substring(c + 1).Trim();
            }
            int length;
            if (int.TryParse(r.Header("Content-Length"), out length) && length > 0)
            {
                if (length > 65536) return null;
                var body = new byte[length];
                for (int got = 0; got < length; ) { int n = s.Read(body, got, length - got); if (n <= 0) return null; got += n; }
                r.Body = Encoding.UTF8.GetString(body);
            }
            return r;
        }

        static void Reply(Stream s, string status, string type, byte[] body, string extra = "")
        {
            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length +
                "\r\nConnection: close\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\n" + extra + "\r\n");
            s.Write(head, 0, head.Length); s.Write(body, 0, body.Length); s.Flush();
        }

        static void Say(Stream s, string status, object json, string extra = "")
        {
            Reply(s, status, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Hub.Json.Serialize(json)), "Cache-Control: no-store\r\n" + extra);
        }

        static object Error(string text) { return new Dictionary<string, object> { { "error", text } }; }

        static bool Same(string a, string b)
        {
            if (a == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static bool Paired(Request r)
        {
            foreach (string part in r.Header("Cookie").Split(';'))
            {
                string p = part.Trim();
                if (p.StartsWith("deskmixer=") && Same(p.Substring(10), Settings.Key)) return true;
            }
            return false;
        }

        static void Serve(TcpClient client, bool local)
        {
            client.NoDelay = true; client.ReceiveTimeout = 10000; client.SendTimeout = 10000;
            Stream s = client.GetStream();
            Request r = ReadRequest(s);
            if (r == null) return;

            // Other websites open in the browser must not be able to reach the mixer.
            if (local && r.Header("Host") != "localhost:" + Port && r.Header("Host") != "127.0.0.1:" + Port) { Say(s, "403 Forbidden", Error("Wrong address")); return; }
            bool post = r.Method == "POST";
            if (post && r.Header("X-Desk-Mixer") != "1") { Say(s, "403 Forbidden", Error("Not allowed")); return; }
            if (!post && r.Method != "GET") { Say(s, "405 Method Not Allowed", Error("Not allowed")); return; }

            if (!post && r.Path == "/")
            {
                Reply(s, "200 OK", "text/html; charset=utf-8", page, "Cache-Control: no-cache\r\nContent-Security-Policy: default-src 'self'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src 'self' data:\r\n");
                return;
            }
            var body = post && r.Body.Length > 0 ? Hub.Json.DeserializeObject(r.Body) as Dictionary<string, object> : null;
            if (body == null) body = new Dictionary<string, object>();
            if (post && r.Path == "/api/pair")
            {
                if (local) Say(s, "200 OK", true);
                else if (Same(Text(body, "key"), Settings.Key))
                    Say(s, "200 OK", true, "Set-Cookie: deskmixer=" + Settings.Key + "; Path=/; Max-Age=31536000; HttpOnly; SameSite=Strict\r\n");
                else Say(s, "403 Forbidden", Error("Not paired"));
                return;
            }
            if (!local && !Paired(r)) { Say(s, "403 Forbidden", Error("Not paired")); return; }

            if (!post && r.Path == "/api/events") Events(s, local);
            else if (!post && r.Path == "/api/layout") Say(s, "200 OK", Settings.LoadLayout(Device(local, r.Query)));
            else if (post && r.Path == "/api/layout") { Settings.SaveLayout(Device(local, r.Query), body); Say(s, "200 OK", true); }
            else if (!post && r.Path == "/icon") Icon(s, r.Query);
            else if (post && r.Path == "/api/update") { string no = Update.Install(); if (no.Length == 0) Say(s, "200 OK", true); else Say(s, "503 Unavailable", Error(no)); }
            else if (post && r.Path == "/api/update/check") { string no = Update.Check(); if (no.Length == 0) Say(s, "200 OK", true); else Say(s, "503 Unavailable", Error(no)); }
            else if (post && r.Path == "/api/chat")
            {
                string channel = Chat.Clean(Text(body, "channel"));
                if (channel == null) Say(s, "400 Bad Request", Error("That isn't a Twitch name. It's the last part of your channel's address."));
                else { Chat.Join(channel); Say(s, "200 OK", true); }
            }
            else if (post && r.Path == "/api/overlay") { string no = Overlay.Change(body); if (no.Length == 0) Say(s, "200 OK", true); else Say(s, "503 Unavailable", Error(no)); }
            else if (post && r.Path == "/api/music") { string no = Music.Press(Text(body, "do")); if (no.Length == 0) Say(s, "200 OK", true); else Say(s, "503 Unavailable", Error(no)); }
            else if (!post && r.Path == "/api/live") Say(s, "200 OK", Studio.Live());
            else if (post && r.Path == "/api/live")
            {
                object on; string trouble = body.TryGetValue("on", out on) && on is bool ? Studio.GoLive((bool)on) : "Say whether to start or stop.";
                if (trouble.Length == 0) Say(s, "200 OK", true); else Say(s, "503 Unavailable", Error(trouble));
            }
            else if (!post && r.Path == "/api/welcome" && local) Say(s, "200 OK", Settings.Welcomed);
            else if (post && r.Path == "/api/welcome" && local) { Settings.Welcomed = true; Settings.Save(); Say(s, "200 OK", true); }
            else if (!post && r.Path == "/api/phone" && local) Say(s, "200 OK", PhoneInfo());
            else if (post && r.Path == "/api/phone" && local)
            {
                object on; body.TryGetValue("on", out on);
                try { SetPhone(on is bool && (bool)on); Say(s, "200 OK", PhoneInfo()); }
                catch (SocketException) { Say(s, "500 Error", Error("Windows would not open a port for phone access.")); }
            }
            else if (!post && r.Path == "/api/fix") Say(s, "200 OK", FixAudio.Report());
            else if (post && r.Path == "/api/fix")
            {
                object on; body.TryGetValue("on", out on);
                Say(s, "200 OK", FixAudio.Act(Text(body, "action"), Text(body, "id"), on is bool && (bool)on));
            }
            else if (post && r.Path == "/api/discord")
            {
                object m, d; body.TryGetValue("mute", out m); body.TryGetValue("deaf", out d);
                if (Discord.Change(m as bool?, d as bool?)) Say(s, "200 OK", true);
                else Say(s, "503 Unavailable", Error("Discord isn't connected"));
            }
            else if (post && r.Path == "/api/discord/setup" && local)
            {
                string id = Text(body, "id").Trim(), secret = Text(body, "secret").Trim();
                ulong number;
                if (id.Length > 0 && (id.Length < 15 || !ulong.TryParse(id, out number))) { Say(s, "400 Bad Request", Error("The Client ID is a long number. Copy it from your app's OAuth2 page.")); return; }
                if (id.Length > 0 && secret.Length == 0 && (Settings.Discord.Secret.Length == 0 || Settings.Discord.Id != id)) { Say(s, "400 Bad Request", Error("Paste the Client Secret too.")); return; }
                Discord.Setup(id, secret); Say(s, "200 OK", true);
            }
            else if (post && r.Path == "/api/streamlabs" && local)
            {
                string host = Text(body, "host").Trim(), token = Text(body, "token").Trim();
                Uri check;
                if (host.Length > 0 && (host.IndexOfAny(new[] { '/', '@', '?', '#', ' ' }) >= 0 || !Uri.TryCreate("ws://" + host + "/", UriKind.Absolute, out check)))
                    { Say(s, "400 Bad Request", Error("That address doesn't look right. It should look like 192.168.1.20.")); return; }
                if (Text(body, "app") == "obs")
                {
                    if (token.Length > 0) Settings.ObsPassword = token; // OBS can also be set to need none; left alone when empty
                    Settings.ObsHost = host; Settings.Obs = true;
                    Settings.Save(); Studio.Reconnect(); Say(s, "200 OK", true); return;
                }
                if (host.Length > 0 && token.Length == 0 && Settings.StreamToken.Length == 0) { Say(s, "400 Bad Request", Error("Paste the API token too.")); return; }
                // The mic level link: left alone when empty, removed with "-" or when Streamlabs is on this PC.
                string mic = Text(body, "mic").Trim();
                Uri level;
                if (host.Length > 0 && mic.Length > 0 && mic != "-" && !MicLink.Read(mic, out level))
                    { Say(s, "400 Bad Request", Error("That isn't a Desk Mixer link. It looks like http://192.168.1.20:8771/# and a long code.")); return; }
                Settings.StreamHost = host;
                if (host.Length == 0) Settings.StreamToken = ""; else if (token.Length > 0) Settings.StreamToken = token;
                if (host.Length == 0 || mic == "-") Settings.MicLink = ""; else if (mic.Length > 0) Settings.MicLink = mic;
                Settings.Obs = false;
                Settings.Save(); Studio.Reconnect();
                Say(s, "200 OK", true);
            }
            else if (post && r.Path == "/api/set")
            {
                object vol, mute; float? v = null; bool? m = null;
                if (body.TryGetValue("vol", out vol) && vol != null)
                {
                    try { v = Convert.ToSingle(vol, CultureInfo.InvariantCulture) / 100f; } catch (Exception) { Say(s, "400 Bad Request", Error("Bad volume")); return; }
                    if (float.IsNaN(v.Value)) { Say(s, "400 Bad Request", Error("Bad volume")); return; }
                    v = Math.Max(0f, Math.Min(1f, v.Value));
                }
                if (body.TryGetValue("mute", out mute) && mute is bool) m = (bool)mute;
                if (Text(body, "kind") != "str") AudioEngine.Set(Text(body, "kind"), Text(body, "id"), v, m);
                else if (!Studio.SetAudio(Text(body, "id"), v, m)) { Say(s, "503 Unavailable", Error("Your streaming app isn't connected")); return; }
                Say(s, "200 OK", true);
            }
            else if (post && r.Path == "/api/scene")
            {
                if (Studio.Switch(Text(body, "id"))) Say(s, "200 OK", true);
                else Say(s, "503 Unavailable", Error("Your streaming app isn't connected"));
            }
            else Say(s, "404 Not Found", Error("Not found"));
        }

        static string Device(bool local, string query) { return local ? "pc" : query == "tablet" ? "tablet" : "phone"; }

        static string Text(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) ? v as string ?? "" : ""; }

        static void Events(Stream s, bool local)
        {
            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-store\r\nConnection: close\r\nX-Accel-Buffering: no\r\n\r\nretry: 1500\n\n");
            s.Write(head, 0, head.Length);
            lock (Hub.Sync) Hub.Clients++;
            AudioEngine.Wake();
            string key = Settings.Key;
            try
            {
                int stateSeen = -1, meterSeen = -1, chatSeen = 0;
                while (local || Settings.Phone && Settings.Key == key)
                {
                    var sb = new StringBuilder();
                    lock (Hub.Sync)
                    {
                        if (stateSeen == Hub.StateVersion && meterSeen == Hub.MeterVersion && chatSeen == Hub.ChatVersion) Monitor.Wait(Hub.Sync, 5000);
                        if (stateSeen != Hub.StateVersion) { sb.Append("event: state\ndata: ").Append(Hub.State).Append("\n\n"); stateSeen = Hub.StateVersion; }
                        if (meterSeen != Hub.MeterVersion) { sb.Append("event: meters\ndata: ").Append(Hub.Meters).Append("\n\n"); meterSeen = Hub.MeterVersion; }
                        if (chatSeen != Hub.ChatVersion) { string news = Chat.Since(chatSeen); chatSeen = Hub.ChatVersion; if (news != null) sb.Append("event: chat\ndata: ").Append(news).Append("\n\n"); }
                    }
                    if (sb.Length == 0) sb.Append("event: ping\ndata: 1\n\n");
                    byte[] data = Encoding.UTF8.GetBytes(sb.ToString());
                    s.Write(data, 0, data.Length);
                }
            }
            finally { lock (Hub.Sync) Hub.Clients--; }
        }

        static void Icon(Stream s, string id)
        {
            byte[] png;
            lock (icons)
            {
                if (!icons.TryGetValue(id, out png))
                {
                    string path = AudioEngine.PathForIcon(id);
                    try
                    {
                        if (path != null)
                            using (Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
                            using (Bitmap bmp = icon.ToBitmap())
                            using (var ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); png = ms.ToArray(); }
                    }
                    catch (Exception e) { Program.Log("icon", e); }
                    if (path != null) icons[id] = png;
                }
            }
            if (png == null) Say(s, "404 Not Found", Error("No icon"));
            else Reply(s, "200 OK", "image/png", png, "Cache-Control: max-age=86400\r\n");
        }

        static object PhoneInfo()
        {
            var addresses = new List<string>();
            try // the address Windows itself would use to reach the network (nothing is sent)
            {
                using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    probe.Connect(IPAddress.Parse("192.0.2.1"), 9);
                    addresses.Add(((IPEndPoint)probe.LocalEndPoint).Address.ToString());
                }
            }
            catch (SocketException) { }
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties p = n.GetIPProperties();
                bool gateway = false;
                foreach (GatewayIPAddressInformation g in p.GatewayAddresses)
                    if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) gateway = true;
                foreach (UnicastIPAddressInformation a in p.UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                        if (gateway && !addresses.Contains(a.Address.ToString())) addresses.Add(a.Address.ToString());
            }
            var urls = addresses.ConvertAll(delegate(string a) { return "http://" + a + ":" + PhonePort + "/#" + Settings.Key; });
            return new Dictionary<string, object> { { "on", Settings.Phone }, { "urls", Settings.Phone ? urls : new List<string>() } };
        }
    }

    // ---------------------------------------------------------------- settings, tray icon, startup
    static class Settings
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskMixer");
        static readonly string file = Path.Combine(Folder, "settings.json");
        public static volatile bool Phone;
        public static volatile string Key;
        public static volatile bool AutoFix;
        public static volatile bool Welcomed; // the first-time questions have been answered, or this PC had Desk Mixer before they existed
        public static volatile string UsualOutput = "", UsualName = "";
        public static volatile string StreamHost = "", StreamToken = ""; // Streamlabs on another PC; the token is stored encrypted for this Windows user
        public static volatile bool Obs; // OBS instead of Streamlabs
        public static volatile string ObsHost = "", ObsPassword = ""; // empty means this PC; the password is stored encrypted
        public static volatile string ChatChannel = "";
        public static volatile bool CheckUpdates = true;
        public static volatile string MicLink = ""; // that PC's Desk Mixer, for its microphone level; stored encrypted too

        public class DiscordApp { public string Id = "", Secret = "", Access = "", Refresh = ""; public long Expires; }
        public static readonly DiscordApp Discord = new DiscordApp();
        static readonly object saveLock = new object();

        static string Lock(string text) { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser)); }
        static string Unlock(string text) { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(text), null, DataProtectionScope.CurrentUser)); }

        public static void Load()
        {
            Directory.CreateDirectory(Folder);
            try
            {
                var d = Hub.Json.DeserializeObject(File.ReadAllText(file)) as Dictionary<string, object>;
                Phone = (bool)d["phone"]; Key = (string)d["key"];
                object welcomed; Welcomed = !d.TryGetValue("welcomed", out welcomed) || (bool)welcomed;
                object host, token;
                if (d.TryGetValue("streamHost", out host) && d.TryGetValue("streamToken", out token))
                {
                    StreamToken = Unlock((string)token);
                    StreamHost = (string)host;
                }
                object app0, own;
                if (d.TryGetValue("studio", out app0)) Obs = app0 as string == "obs";
                if (d.TryGetValue("obsHost", out own)) ObsHost = own as string ?? "";
                if (d.TryGetValue("obsPassword", out own)) try { ObsPassword = Unlock((string)own); } catch (CryptographicException) { }
                object check; if (d.TryGetValue("checkUpdates", out check) && check is bool) CheckUpdates = (bool)check;
                object chat; if (d.TryGetValue("chat", out chat)) ChatChannel = Chat.Clean((string)chat) ?? "";
                object over; if (d.TryGetValue("overlay", out over)) Overlay.Load(over as Dictionary<string, object>);
                object mic;
                if (d.TryGetValue("micLink", out mic)) try { MicLink = Unlock((string)mic); } catch (CryptographicException) { }
                object usual, usualName, auto;
                if (d.TryGetValue("usualOutput", out usual) && d.TryGetValue("usualName", out usualName)) { UsualOutput = (string)usual; UsualName = (string)usualName; }
                if (d.TryGetValue("autoFix", out auto)) AutoFix = (bool)auto;
                object app;
                if (d.TryGetValue("discord", out app))
                {
                    string[] v = Unlock((string)app).Split('\n');
                    if (v.Length == 5) { Discord.Id = v[0]; Discord.Secret = v[1]; Discord.Access = v[2]; Discord.Refresh = v[3]; Discord.Expires = long.Parse(v[4]); }
                }
            }
            catch (Exception) { }
            if (string.IsNullOrEmpty(Key) || Key.Length != 32) { NewKey(); Save(); }
        }

        // What is hidden and in which order. The PC, phones and tablets each keep their own; the others start from the PC's.
        static readonly object layoutLock = new object();
        static string LayoutFile(string device) { return Path.Combine(Folder, "layout-" + device + ".json"); }

        static volatile bool wantsChat, lookedForChat;
        public static bool WantsChat { get { if (!lookedForChat) FindChat(); return wantsChat; } }
        static void FindChat() // whether any device shows the chat panel
        {
            bool any = false;
            lock (layoutLock)
                foreach (string device in new[] { "pc", "phone", "tablet" })
                    try
                    {
                        if (!File.Exists(LayoutFile(device))) continue;
                        object extras; var d = Hub.Json.DeserializeObject(File.ReadAllText(LayoutFile(device))) as Dictionary<string, object>;
                        if (d != null && d.TryGetValue("extras", out extras) && extras is object[] && Array.IndexOf((object[])extras, "chat") >= 0) any = true;
                    }
                    catch (ArgumentException) { } catch (IOException) { }
            wantsChat = any; lookedForChat = true;
        }

        public static object LoadLayout(string device)
        {
            lock (layoutLock)
            {
                string path = LayoutFile(device);
                if (!File.Exists(path)) path = LayoutFile("pc");
                if (!File.Exists(path)) return new Dictionary<string, object>();
                try { return Hub.Json.DeserializeObject(File.ReadAllText(path)) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
                catch (ArgumentException e) { Program.Log("layout", e); return new Dictionary<string, object>(); }
            }
        }

        public static void SaveLayout(string device, Dictionary<string, object> layout)
        {
            lock (layoutLock) File.WriteAllText(LayoutFile(device), Hub.Json.Serialize(layout));
            FindChat(); Chat.Wake();
        }

        public static void NewKey()
        {
            var b = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(b);
            Key = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }

        public static void Save()
        {
            var d = new Dictionary<string, object> { { "phone", Phone }, { "key", Key }, { "welcomed", Welcomed }, { "checkUpdates", CheckUpdates }, { "autoFix", AutoFix }, { "usualOutput", UsualOutput }, { "usualName", UsualName } };
            if (StreamHost.Length > 0)
            {
                d["streamHost"] = StreamHost;
                d["streamToken"] = Lock(StreamToken);
            }
            if (Obs) d["studio"] = "obs";
            if (ObsHost.Length > 0) d["obsHost"] = ObsHost;
            if (ObsPassword.Length > 0) d["obsPassword"] = Lock(ObsPassword);
            if (ChatChannel.Length > 0) d["chat"] = ChatChannel;
            if (MicLink.Length > 0) d["micLink"] = Lock(MicLink);
            var over = Overlay.Keep(); if (over != null) d["overlay"] = over;
            lock (Discord)
                if (Discord.Id.Length > 0) d["discord"] = Lock(string.Join("\n", Discord.Id, Discord.Secret, Discord.Access, Discord.Refresh, Discord.Expires.ToString()));
            lock (saveLock) File.WriteAllText(file, Hub.Json.Serialize(d));
        }
    }

    static class Program
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static readonly object logLock = new object();
        static int logged;

        public static void Log(string where, Exception e)
        {
            lock (logLock)
            {
                if (logged++ > 500) return;
                try { File.AppendAllText(Path.Combine(Settings.Folder, "log.txt"), DateTime.Now.ToString("s") + " " + where + ": " + e + Environment.NewLine); } catch { }
            }
        }

        public static void Relaunch() { try { Process.Start(Application.ExecutablePath, "/quiet /wait"); } catch (Exception e) { Log("relaunch", e); return; } Environment.Exit(0); }

        static void OpenPage(int port) { try { Process.Start("http://localhost:" + port + "/"); } catch (Exception e) { Log("open", e); } }

        [STAThread]
        static void Main(string[] args)
        {
            try { Environment.CurrentDirectory = Environment.SystemDirectory; } catch (Exception) { } // an update starts this from inside its own folder, and Windows keeps a folder that is in use, so the next update couldn't clear it
            bool quiet = Array.IndexOf(args, "/quiet") >= 0;
            string portFile = Path.Combine(Settings.Folder, "port.txt");
            bool first;
            using (var mutex = new Mutex(true, "DeskMixer.SingleInstance", out first))
            {
                if (!first && Array.IndexOf(args, "/wait") >= 0) try { first = mutex.WaitOne(10000); } catch (AbandonedMutexException) { first = true; }
                if (!first)
                {
                    int port;
                    try { port = int.Parse(File.ReadAllText(portFile)); } catch { port = 8770; }
                    OpenPage(port); return;
                }
                try
                {
                    Settings.Load();
                    try { File.Delete(Path.Combine(Settings.Folder, "log.txt")); } catch { }
                    Web.Patient = Array.IndexOf(args, "/wait") >= 0;
                    Web.Start();
                    File.WriteAllText(portFile, Web.Port.ToString());
                }
                catch (Exception e)
                {
                    Log("start", e);
                    MessageBox.Show("Desk Mixer couldn't start.\n\n" + e.Message, "Desk Mixer"); return;
                }
                AudioEngine.Start();
                Voicemeeter.Start();
                FixAudio.Start();
                Streamlabs.Start();
                Obs.Start();
                MicLink.Status = Settings.MicLink.Length > 0 ? "connecting" : "";
                MicLink.Start();
                Music.Start();
                Chat.Start();
                Overlay.Start();
                Update.Start();
                Discord.Start();

                Application.EnableVisualStyles();
                Icon icon;
                try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { icon = SystemIcons.Application; }
                using (var tray = new NotifyIcon { Text = "Desk Mixer", Icon = icon })
                {
                    var menu = new ContextMenuStrip();
                    menu.Items.Add("Open Desk Mixer", null, delegate { OpenPage(Web.Port); });
                    var startup = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) startup.Checked = k != null && k.GetValue("DeskMixer") != null;
                    startup.CheckedChanged += delegate
                    {
                        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                            if (startup.Checked) k.SetValue("DeskMixer", "\"" + Application.ExecutablePath + "\" /quiet");
                            else k.DeleteValue("DeskMixer", false);
                    };
                    menu.Items.Add(startup);
                    var check = new ToolStripMenuItem("Check for updates") { CheckOnClick = true, Checked = Settings.CheckUpdates };
                    check.CheckedChanged += delegate { Settings.CheckUpdates = check.Checked; Settings.Save(); if (check.Checked) Update.Wake(); };
                    menu.Items.Add(check);
                    ToolStripItem ready = menu.Items.Add("", null, delegate { OpenPage(Web.Port); });
                    menu.Opening += delegate { ready.Visible = Update.Ready.Length > 0; ready.Text = "Update to " + Update.Ready + "..."; };
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add("Quit", null, delegate { Application.Exit(); });
                    tray.ContextMenuStrip = menu;
                    tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenPage(Web.Port); };
                    tray.Visible = true;
                    if (!quiet) OpenPage(Web.Port);
                    Application.Run();
                    tray.Visible = false;
                }
            }
        }
    }
}
