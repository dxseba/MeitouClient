using System.Diagnostics;
using System.Net.Sockets;
using Meitou.Content;

namespace Meitou.SentientSands;

sealed class Companion(string folder, SentientSettings settings, Action<string> log)
{
    Process? _child;
    static string? FindServer(string folder)
    {
        const string item = "3819590113";
        string? Check(string? root)
        {
            if (root is null || !GameFiles.Exists(Path.Combine(root, "SentientSandsRebirth.mod"))) return null;
            var server = GameFiles.Resolve(Path.Combine(root, "server"));
            return GameFiles.Exists(Path.Combine(server, "main.py")) ? server : null;
        }
        var sibling = Check(Path.Combine(folder, "..", item));
        if (sibling is not null) return sibling;
        if (GameInstall.Locate() is not { } install) return null;
        return Check(ModList.Discover(install).FirstOrDefault(m => m.Name == "SentientSandsRebirth" && !m.HasCode)?.Folder);
    }

    static async Task<bool> Listening()
    {
        using var socket = new TcpClient();
        try { await socket.ConnectAsync("127.0.0.1", 5000); return true; }
        catch (SocketException) { return false; }
    }

    public async Task Start(Action<string> notify)
    {
        if (!settings.AutoStart || settings.ServerUrl.TrimEnd('/') is not ("http://127.0.0.1:5000" or "http://localhost:5000")) return;
        try
        {
            if (await Listening()) { log("Port 5000 already in use. Skipping companion launch."); return; }
            var server = FindServer(folder) ?? throw new FileNotFoundException("Install Sentient Sands Rebirth (Workshop 3819590113).");
            var launcher = GameFiles.Resolve(Path.Combine(folder, "companion.py"));
            if (!File.Exists(launcher)) throw new FileNotFoundException("Missing companion.py. Update the Meitou port.");
            string bundled = GameFiles.Resolve(Path.Combine(server, "python", "python.exe"));
            string python = OperatingSystem.IsWindows() && File.Exists(bundled) ? bundled : OperatingSystem.IsWindows() ? "python.exe" : "python3";
            var start = new ProcessStartInfo(python)
            {
                WorkingDirectory = server, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardError = true,
                ArgumentList = { "-B", launcher, server, "--managed" }
            };
            if (!OperatingSystem.IsWindows())
                start.Environment["MEITOU_SSR_SOCKET"] = Path.Combine(Path.GetTempPath(), "CoreFxPipe_SentientSands");
            if (settings.OpenDashboard && !GameFiles.Exists(Path.Combine(server, "config", "llm_config.json")))
                start.ArgumentList.Add("--open-browser");
            string? missing = null;
            _child = new Process { StartInfo = start };
            _child.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is { } line && line.StartsWith("ModuleNotFoundError:", StringComparison.Ordinal)) missing = line;
            };
            _child.Start();
            _child.BeginErrorReadLine();
            for (int i = 0; i < 150; i++)
            {
                await Task.Delay(200);
                if (_child.HasExited)
                {
                    _child.WaitForExit();
                    if (missing is not null)
                        throw new IOException($"{missing}. Python: {python}. Verify Sentient Sands Rebirth (3819590113) and its server/python folder. Launch through Meitou.");
                    throw new IOException( $"Server exited ({_child.ExitCode}). Check the original server logs and Python dependencies.");
                }
                if (await Listening()) { log("Companion ready on 127.0.0.1:5000."); return; }
            }
            throw new TimeoutException("Server still unavailable after 30 seconds. Check the original server logs.");
        }
        catch (Exception e)
        {
            string reason = e is System.ComponentModel.Win32Exception ? "Cannot launch Python. Check Python 3 and the original server installation." : e.Message;
            log(reason);
            notify("NOTIFY: Sentient Sands: " + reason);
        }
    }
}
