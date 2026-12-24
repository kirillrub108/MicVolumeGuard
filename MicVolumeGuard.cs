using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

public enum EDataFlow { eRender = 0, eCapture = 1, eAll = 2 }
public enum ERole { eConsole = 0, eMultimedia = 1, eCommunications = 2 }

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
public class MMDeviceEnumerator { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMMDeviceEnumerator {
    [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
    [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);
    [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMMDeviceCollection {
    [PreserveSig] int GetCount(out uint pcDevices);
    [PreserveSig] int Item(uint nDevice, out IMMDevice ppDevice);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMMDevice {
    [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
    [PreserveSig] int GetState(out int pdwState);
}

[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IPropertyStore {
    [PreserveSig] int GetCount(out int cProps);
    [PreserveSig] int GetAt(int iProp, out PropertyKey pkey);
    [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant pv);
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct PropertyKey { public Guid fmtid; public uint pid; }

[StructLayout(LayoutKind.Explicit)]
public struct PropVariant {
    [FieldOffset(0)] public short vt;
    [FieldOffset(8)] public IntPtr ptrVal;
    public override string ToString() {
        if (vt == 31 && ptrVal != IntPtr.Zero) return Marshal.PtrToStringUni(ptrVal);
        return "";
    }
}

[Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioEndpointVolumeCallback {
    [PreserveSig] int OnNotify(IntPtr pNotifyData);
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioEndpointVolume {
    [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
    [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
    [PreserveSig] int GetChannelCount(out uint pnChannelCount);
    [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
    [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
    [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
    [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
    [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
    [PreserveSig] int GetMute(out bool pbMute);
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct NotifyData {
    public Guid guidEventContext;
    [MarshalAs(UnmanagedType.Bool)] public bool bMuted;
    public float fMasterVolume;
}

public class VolumeCallback : IAudioEndpointVolumeCallback {
    private readonly Action<Guid, float> _onNotify;
    public VolumeCallback(Action<Guid, float> cb) { _onNotify = cb; }
    public int OnNotify(IntPtr pNotifyData) {
        try {
            if (pNotifyData == IntPtr.Zero) return 0;
            NotifyData nd = (NotifyData)Marshal.PtrToStructure(pNotifyData, typeof(NotifyData));
            _onNotify(nd.guidEventContext, nd.fMasterVolume);
        } catch { }
        return 0;
    }
}

public class GuardContext : ApplicationContext {
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    private static readonly Guid OwnContextGuid = new Guid("B7E4C91A-2F3D-4A5B-9C8E-6D1F0A3B5C7D");
    private readonly string _dir;
    private readonly string _cfgPath;
    private readonly string _logPath;
    private readonly Mutex _mutex;
    private bool _ownMutex = false;

    private int _targetPercent = 100;
    private bool _enabled = true;
    private string _deviceId = "";
    private string _deviceName = "";

    private readonly object _sync = new object();
    private readonly List<KeyValuePair<Guid, float>> _events = new List<KeyValuePair<Guid, float>>();
    private VolumeCallback _callback;
    private IMMDevice _dev;
    private IAudioEndpointVolume _vol;
    private string _attachedId = "";

    private NotifyIcon _tray;
    private ContextMenuStrip _menu;
    private ToolStripMenuItem _statusItem;
    private ToolStripMenuItem _enabledItem;
    private ToolStripMenuItem _presetMenu;
    private Dictionary<int, ToolStripMenuItem> _presetItems = new Dictionary<int, ToolStripMenuItem>();
    private System.Windows.Forms.Timer _procTimer;
    private System.Windows.Forms.Timer _healthTimer;
    private DateTime _lastLogTime = DateTime.MinValue;
    private int _suppressedLogs = 0;
    private DateTime _lastDuckingCheck = DateTime.MinValue;

    private static readonly HashSet<string> AllowedUiProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "SystemSettings", "ApplicationFrameHost", "control", "SndVol", "mmc", "explorer",
        "ShellExperienceHost", "SearchHost", "SearchApp", "TextInputHost", "MicVolumeGuard"
    };

    public GuardContext() {
        string mname = "Local\\MicVolumeGuard_" + Process.GetCurrentProcess().SessionId;
        bool createdNew = false;
        _mutex = new Mutex(true, mname, out createdNew);
        _ownMutex = createdNew;
        if (!createdNew) { Environment.Exit(0); return; }

        _dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
        _cfgPath = Path.Combine(_dir, "config.ini");
        _logPath = Path.Combine(_dir, "guard.log");

        bool hasCfg = File.Exists(_cfgPath);
        LoadConfig();
        if (!hasCfg) {
            EnsureDevice();
            float cur;
            if (TryGetVolume(out cur)) _targetPercent = (int)Math.Round(cur * 100);
            SaveConfig();
        }

        EnsureDevice();
        EnforceDucking();
        BuildTray();

        _procTimer = new System.Windows.Forms.Timer();
        _procTimer.Interval = 120;
        _procTimer.Tick += delegate { ProcessQueue(); };
        _procTimer.Start();

        _healthTimer = new System.Windows.Forms.Timer();
        _healthTimer.Interval = 2000;
        _healthTimer.Tick += delegate { HealthCheck(); };
        _healthTimer.Start();

        Log("Служба защиты запущена. Эталон: " + _targetPercent + "%, защита: " + (_enabled ? "ВКЛ" : "ВЫКЛ"));
    }

    private void BuildTray() {
        _menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem();
        _statusItem.Enabled = false;
        _menu.Items.Add(_statusItem);

        var openSettings = new ToolStripMenuItem("Открыть настройки микрофона Windows");
        openSettings.Click += delegate {
            try { Process.Start("ms-settings:sound"); } catch { }
        };
        _menu.Items.Add(openSettings);

        _presetMenu = new ToolStripMenuItem("Эталонный уровень");
        int[] presets = new int[] { 40, 50, 60, 70, 80, 90, 100 };
        foreach (int p in presets) {
            var mi = new ToolStripMenuItem(p + "%");
            int captured = p;
            mi.Click += delegate { SetTarget(captured, true); };
            _presetItems[p] = mi;
            _presetMenu.DropDownItems.Add(mi);
        }
        var custom = new ToolStripMenuItem("Другой процент...");
        custom.Click += delegate { PromptCustomTarget(); };
        _presetMenu.DropDownItems.Add(new ToolStripSeparator());
        _presetMenu.DropDownItems.Add(custom);
        _menu.Items.Add(_presetMenu);

        var adoptCurrent = new ToolStripMenuItem("Текущий уровень Windows — сделать эталоном");
        adoptCurrent.Click += delegate {
            float cur;
            if (TryGetVolume(out cur)) SetTarget((int)Math.Round(cur * 100), true);
        };
        _menu.Items.Add(adoptCurrent);

        var bindDefault = new ToolStripMenuItem("Привязать защиту к текущему микрофону по умолчанию");
        bindDefault.Click += delegate {
            try {
                var en = (IMMDeviceEnumerator)(new MMDeviceEnumerator());
                IMMDevice d;
                if (en.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eConsole, out d) == 0) {
                    string id; d.GetId(out id);
                    string fn = FriendlyName(d);
                    _deviceId = id;
                    _deviceName = fn;
                    SaveConfig();
                    Attach(d, fn);
                    Log("Привязка изменена на устройство по умолчанию: " + fn + " (" + id + ")");
                    MessageBox.Show("Теперь защита следит за микрофоном: " + fn, "MicVolumeGuard", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            } catch (Exception ex) { MessageBox.Show("Ошибка: " + ex.Message); }
        };
        _menu.Items.Add(bindDefault);

        _enabledItem = new ToolStripMenuItem("Защита включена");
        _enabledItem.Click += delegate {
            _enabled = !_enabled;
            SaveConfig();
            if (_enabled) RestoreNow("Включение защиты — восстановление эталона");
            RefreshMenu();
        };
        _menu.Items.Add(_enabledItem);

        _menu.Items.Add(new ToolStripSeparator());
        var openLog = new ToolStripMenuItem("Открыть журнал перехватов");
        openLog.Click += delegate {
            try {
                if (!File.Exists(_logPath)) File.WriteAllText(_logPath, "", Encoding.UTF8);
                Process.Start(_logPath);
            } catch { }
        };
        _menu.Items.Add(openLog);

        var exitItem = new ToolStripMenuItem("Выход из программы");
        exitItem.Click += delegate { ExitApp(); };
        _menu.Items.Add(exitItem);

        _tray = new NotifyIcon();
        _tray.Icon = CreateIcon();
        _tray.ContextMenuStrip = _menu;
        _tray.Visible = true;
        _tray.DoubleClick += delegate { try { Process.Start("ms-settings:sound"); } catch { } };
        RefreshMenu();
    }

    private void PromptCustomTarget() {
        using (var f = new Form()) {
            f.Text = "Эталонный уровень микрофона";
            f.Width = 320; f.Height = 150;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterScreen;
            f.TopMost = true;
            var lbl = new Label() { Left = 12, Top = 12, Width = 280, Text = "Уровень микрофона (1-100%):" };
            var tb = new TextBox() { Left = 12, Top = 36, Width = 100, Text = _targetPercent.ToString() };
            var btn = new Button() { Left = 130, Top = 34, Width = 110, Text = "Сохранить", DialogResult = DialogResult.OK };
            f.Controls.Add(lbl); f.Controls.Add(tb); f.Controls.Add(btn);
            f.AcceptButton = btn;
            if (f.ShowDialog() == DialogResult.OK) {
                int v;
                if (int.TryParse(tb.Text, out v) && v >= 1 && v <= 100) SetTarget(v, true);
            }
        }
    }

    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr hIcon);

    private Icon CreateIcon() {
        using (var bmp = new Bitmap(32, 32)) {
            using (var g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color bg = _enabled ? Color.FromArgb(34, 139, 70) : Color.FromArgb(120, 120, 120);
                using (var b = new SolidBrush(bg)) g.FillEllipse(b, 1, 1, 30, 30);
                using (var w = new Pen(Color.White, 2.5f)) {
                    g.DrawRectangle(w, 12, 7, 8, 12);
                    g.DrawArc(w, 8, 11, 16, 12, 0, 180);
                    g.DrawLine(w, 16, 22, 16, 27);
                    g.DrawLine(w, 11, 27, 21, 27);
                }
            }
            IntPtr h = bmp.GetHicon();
            try {
                using (Icon tmp = Icon.FromHandle(h)) {
                    return (Icon)tmp.Clone();
                }
            } finally {
                DestroyIcon(h);
            }
        }
    }

    private void RefreshMenu() {
        if (_tray == null) return;
        _statusItem.Text = string.Format("Защита уровня микрофона: {0} (эталон {1}%)", _enabled ? "ВКЛ" : "ПАУЗА", _targetPercent);
        _enabledItem.Checked = _enabled;
        foreach (var kv in _presetItems) kv.Value.Checked = (kv.Key == _targetPercent);
        _tray.Text = string.Format("Защита микрофона: {0} ({1}%)", _enabled ? "ВКЛ" : "ПАУЗА", _targetPercent);
        _tray.Icon = CreateIcon();
    }

    private void SetTarget(int percent, bool applyNow) {
        _targetPercent = Math.Max(1, Math.Min(100, percent));
        SaveConfig();
        RefreshMenu();
        if (applyNow) RestoreNow("Ручная установка эталона");
    }

    private void LoadConfig() {
        try {
            if (!File.Exists(_cfgPath)) return;
            foreach (string line in File.ReadAllLines(_cfgPath, Encoding.UTF8)) {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k == "TargetPercent") { int p; if (int.TryParse(v, out p) && p >= 1 && p <= 100) _targetPercent = p; }
                else if (k == "Enabled") { _enabled = (v == "1" || v.ToLower() == "true"); }
                else if (k == "DeviceId") { _deviceId = v; }
                else if (k == "DeviceName") { _deviceName = v; }
            }
        } catch { }
    }

    private void SaveConfig() {
        try {
            var lines = new string[] {
                "TargetPercent=" + _targetPercent,
                "Enabled=" + (_enabled ? "1" : "0"),
                "DeviceId=" + _deviceId,
                "DeviceName=" + _deviceName
            };
            File.WriteAllLines(_cfgPath, lines, Encoding.UTF8);
        } catch { }
    }

    private void Log(string msg) {
        try {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + msg + Environment.NewLine;
            File.AppendAllText(_logPath, line, Encoding.UTF8);
            var fi = new FileInfo(_logPath);
            if (fi.Length > 600000) {
                string all = File.ReadAllText(_logPath, Encoding.UTF8);
                File.WriteAllText(_logPath, all.Substring(all.Length / 2), Encoding.UTF8);
            }
        } catch { }
    }

    private static string FriendlyName(IMMDevice dev) {
        try {
            IPropertyStore ps;
            if (dev.OpenPropertyStore(0, out ps) != 0) return "";
            PropertyKey pk = new PropertyKey();
            pk.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
            pk.pid = 14;
            PropVariant pv;
            if (ps.GetValue(ref pk, out pv) == 0) return pv.ToString();
        } catch { }
        return "";
    }

    private IMMDevice FindPreferredDevice() {
        try {
            var en = (IMMDeviceEnumerator)(new MMDeviceEnumerator());

            // First run / no configured device: use current default capture device
            if (string.IsNullOrEmpty(_deviceId)) {
                IMMDevice def;
                if (en.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eConsole, out def) == 0) {
                    string id; def.GetId(out id);
                    _deviceId = id;
                    _deviceName = FriendlyName(def);
                    SaveConfig();
                    return def;
                }
            }

            // Preferred: configured endpoint is active
            IMMDevice d;
            if (en.GetDevice(_deviceId, out d) == 0) {
                int st; d.GetState(out st);
                if (st == 1) return d;
            }

            // Fallback: same physical mic re-enumerated on another port (same friendly name)
            IMMDeviceCollection coll;
            if (en.EnumAudioEndpoints(EDataFlow.eCapture, 1, out coll) == 0) {
                uint count; coll.GetCount(out count);
                for (uint i = 0; i < count; i++) {
                    IMMDevice cd;
                    if (coll.Item(i, out cd) == 0) {
                        string fn = FriendlyName(cd);
                        if (!string.IsNullOrEmpty(_deviceName) && string.Equals(fn, _deviceName, StringComparison.OrdinalIgnoreCase)) {
                            string id; cd.GetId(out id);
                            if (_deviceId != id) {
                                _deviceId = id;
                                _deviceName = fn;
                                SaveConfig();
                            }
                            return cd;
                        }
                    }
                }
            }
        } catch { }
        return null;
    }

    private void EnsureDevice() {
        IMMDevice pref = FindPreferredDevice();
        if (pref == null) {
            if (_vol != null && _callback != null) {
                try { _vol.UnregisterControlChangeNotify(_callback); } catch { }
            }
            _vol = null; _dev = null; _attachedId = "";
            return;
        }
        string id; pref.GetId(out id);
        if (_vol == null || id != _attachedId) {
            Attach(pref, FriendlyName(pref));
        }
    }

    private void Attach(IMMDevice dev, string name) {
        try {
            if (_vol != null && _callback != null) {
                try { _vol.UnregisterControlChangeNotify(_callback); } catch { }
            }
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object o;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return;
            _vol = (IAudioEndpointVolume)o;
            _dev = dev;
            _callback = new VolumeCallback(OnVolumeNotify);
            _vol.RegisterControlChangeNotify(_callback);
            _dev.GetId(out _attachedId);
            _deviceName = name;
            Log("Подключено к микрофону: " + name + " (" + _attachedId + ")");
            if (_enabled) RestoreNow("Первичная инициализация защиты");
        } catch (Exception ex) {
            Log("Ошибка подключения: " + ex.Message);
        }
    }

    private void OnVolumeNotify(Guid context, float volume) {
        lock (_sync) {
            _events.Add(new KeyValuePair<Guid, float>(context, volume));
        }
    }

    private static string ForegroundProcessName() {
        try {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return "";
            uint pid; GetWindowThreadProcessId(h, out pid);
            using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName;
        } catch { return ""; }
    }

    private bool TryGetVolume(out float val) {
        val = 0;
        if (_vol == null) return false;
        try {
            float s;
            int hr = _vol.GetMasterVolumeLevelScalar(out s);
            if (hr == 0) { val = s; return true; }
        } catch { }
        return false;
    }

    private void RestoreNow(string reason) {
        if (_vol == null) return;
        float target = (float)_targetPercent / 100.0f;
        float cur;
        TryGetVolume(out cur);
        try {
            Guid ctx = OwnContextGuid;
            _vol.SetMasterVolumeLevelScalar(target, ref ctx);
            Log(reason + ": уровень был " + Math.Round(cur * 100) + "%, установлен " + _targetPercent + "%.");
        } catch (Exception ex) {
            Log("Ошибка восстановления уровня: " + ex.Message);
        }
    }

    private void ProcessQueue() {
        List<KeyValuePair<Guid, float>> batch = null;
        lock (_sync) {
            if (_events.Count > 0) {
                batch = new List<KeyValuePair<Guid, float>>(_events);
                _events.Clear();
            }
        }
        if (batch == null) return;

        float lastVol = -1;
        bool any = false;
        foreach (var kv in batch) {
            if (kv.Key == OwnContextGuid) continue;
            lastVol = kv.Value;
            any = true;
        }
        if (!any || !_enabled) return;

        EnsureDevice();
        float targetScalar = (float)_targetPercent / 100.0f;
        float cur;
        if (!TryGetVolume(out cur)) { _vol = null; return; }
        if (Math.Abs(cur - targetScalar) < 0.004f) return;

        string fg = ForegroundProcessName();
        if (AllowedUiProcesses.Contains(fg)) {
            int np = (int)Math.Round(lastVol * 100);
            if (np >= 1 && np <= 100) {
                _targetPercent = np;
                SaveConfig();
                RefreshMenu();
                Log("Ручное изменение уровня принято за новый эталон: " + _targetPercent + "% (через " + fg + ")");
            }
            return;
        }

        try {
            Guid ctx = OwnContextGuid;
            _vol.SetMasterVolumeLevelScalar(targetScalar, ref ctx);
        } catch { _vol = null; return; }

        DateTime now = DateTime.Now;
        if ((now - _lastLogTime).TotalSeconds < 4) {
            _suppressedLogs++;
        } else {
            string extra = _suppressedLogs > 0 ? (" (ещё попыток: " + _suppressedLogs + ")") : "";
            Log("ПЕРЕХВАЧЕНО самопроизвольное изменение уровня: стало " + Math.Round(cur * 100) + "%, восстановлено " + _targetPercent + "%." + extra + " Активное окно в момент изменения: " + (string.IsNullOrEmpty(fg) ? "(фоновый процесс)" : fg));
            _lastLogTime = now;
            _suppressedLogs = 0;
        }
    }

    private void HealthCheck() {
        try {
            EnsureDevice();
            float cur;
            if (!TryGetVolume(out cur)) { _vol = null; return; }
            if (_enabled && Math.Abs(cur - (float)_targetPercent / 100f) > 0.004f) {
                string fg = ForegroundProcessName();
                if (AllowedUiProcesses.Contains(fg)) {
                    int np = (int)Math.Round(cur * 100);
                    if (np >= 1 && np <= 100) { _targetPercent = np; SaveConfig(); RefreshMenu(); }
                } else {
                    RestoreNow("Плановая проверка — отклонение уровня");
                }
            }
            if ((DateTime.Now - _lastDuckingCheck).TotalMinutes > 2) {
                EnforceDucking();
                _lastDuckingCheck = DateTime.Now;
            }
        } catch { }
    }

    private void EnforceDucking() {
        try {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Multimedia\Audio", true)) {
                if (k != null) {
                    object v = k.GetValue("UserDuckingPreference");
                    if (v == null || Convert.ToInt32(v) != 3) k.SetValue("UserDuckingPreference", 3, RegistryValueKind.DWord);
                }
            }
        } catch { }
    }

    private void ExitApp() {
        try {
            if (_vol != null && _callback != null) _vol.UnregisterControlChangeNotify(_callback);
        } catch { }
        Log("Программа остановлена пользователем.");
        if (_tray != null) _tray.Visible = false;
        if (_procTimer != null) _procTimer.Stop();
        if (_healthTimer != null) _healthTimer.Stop();
        ExitThread();
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            try { if (_tray != null) _tray.Dispose(); } catch { }
            try { if (_ownMutex && _mutex != null) _mutex.ReleaseMutex(); } catch { }
        }
        base.Dispose(disposing);
    }
}

public static class Program {
    [STAThread]
    public static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new GuardContext());
    }
}
