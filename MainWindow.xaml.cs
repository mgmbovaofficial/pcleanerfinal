using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.IO;

namespace CleanMyPC.Gaming;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<int, ProcessPriorityClass> _originalPriorities = new();
    private long _lastIdle, _lastKernel, _lastUser;
    private bool _hasCpuSample;
    private int _eligibleFiles;

    private static readonly string[] GameProcessNames =
    {
        "FortniteClient-Win64-Shipping", "Minecraft.Windows", "Minecraft",
        "javaw", "RobloxPlayerBeta"
    };

    public MainWindow()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => RefreshStats();
        _timer.Start();
        RefreshStats();
        RefreshGames();
    }

    private void RefreshStats()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            long i = ToLong(idle), k = ToLong(kernel), u = ToLong(user);
            if (_hasCpuSample)
            {
                long total = (k - _lastKernel) + (u - _lastUser);
                double cpu = total <= 0 ? 0 : Math.Clamp(100.0 * (total - (i - _lastIdle)) / total, 0, 100);
                CpuText.Text = $"{cpu:0}%";
                CpuBar.Value = cpu;
            }
            _lastIdle = i; _lastKernel = k; _lastUser = u; _hasCpuSample = true;
        }

        var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (GlobalMemoryStatusEx(ref memory))
        {
            double used = 100.0 - memory.MemoryLoad;
            RamText.Text = $"{used:0}%";
            RamBar.Value = used;
        }
    }

    private void RefreshGames()
    {
        var found = Process.GetProcesses()
            .Where(p => { try { return GameProcessNames.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase); } catch { return false; } })
            .Select(p => { try { return $"{p.ProcessName} (PID {p.Id})"; } catch { return null; } })
            .Where(s => s != null).ToArray();
        GamesText.Text = found.Length == 0 ? "No supported game detected." : string.Join(Environment.NewLine, found);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshGames();

    private void Boost_Click(object sender, RoutedEventArgs e)
    {
        int changed = 0;
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (!GameProcessNames.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase)) continue;
                if (!_originalPriorities.ContainsKey(process.Id))
                    _originalPriorities[process.Id] = process.PriorityClass;
                process.PriorityClass = ProcessPriorityClass.AboveNormal;
                changed++;
            }
            catch { /* Access denied, exited process, or protected process: safely skip. */ }
            finally { process.Dispose(); }
        }

        BoostStatus.Text = changed == 0
            ? "No supported running game found, or Windows denied the priority change."
            : $"Applied AboveNormal priority to {changed} game process(es). Restore when finished.";
        RefreshGames();
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        int restored = 0;
        foreach (var item in _originalPriorities.ToArray())
        {
            try
            {
                using var p = Process.GetProcessById(item.Key);
                p.PriorityClass = item.Value;
                restored++;
            }
            catch { }
        }
        _originalPriorities.Clear();
        BoostStatus.Text = $"Restored {restored} process priority setting(s) where the process was still running.";
    }

    private void Scan_Click(object sender, RoutedEventArgs e)
    {
        string temp = Path.GetTempPath();
        DateTime cutoff = DateTime.Now.AddDays(-7);
        _eligibleFiles = 0;
        long bytes = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(temp, "*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.LastWriteTime < cutoff) { _eligibleFiles++; bytes += info.Length; }
                }
                catch { }
            }
            CleanupStatus.Text = $"{_eligibleFiles} file(s) eligible • {bytes / 1024d / 1024d:0.0} MB estimated. Only top-level temp files are scanned.";
        }
        catch (Exception ex) { CleanupStatus.Text = $"Scan failed: {ex.Message}"; }
    }

    private void Clean_Click(object sender, RoutedEventArgs e)
    {
        if (_eligibleFiles == 0)
        {
            MessageBox.Show("Scan first. No eligible files are currently listed.", "CleanMyPC");
            return;
        }
        var answer = MessageBox.Show($"Delete files older than 7 days from your user temp folder? Locked files will be skipped.", "Confirm cleanup", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        string temp = Path.GetTempPath();
        DateTime cutoff = DateTime.Now.AddDays(-7);
        int deleted = 0, skipped = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(temp, "*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    if (File.GetLastWriteTime(file) < cutoff) { File.Delete(file); deleted++; }
                }
                catch { skipped++; }
            }
            CleanupStatus.Text = $"Deleted {deleted} file(s); skipped {skipped} locked or inaccessible file(s).";
            _eligibleFiles = 0;
        }
        catch (Exception ex) { CleanupStatus.Text = $"Cleanup stopped: {ex.Message}"; }
    }

    private static long ToLong(FileTime t) => ((long)t.High << 32) | (uint)t.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime { public int Low; public int High; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
