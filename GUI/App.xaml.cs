using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Windows;
using GUI.BLL;
using GUI.Services;
using GUI.Views;

namespace GUI;

public partial class App : Application
{
    private Process? _localApiProcess;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DamBaoApiDangChay();
        MoManHinhDangNhapVaChinh();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_localApiProcess is { HasExited: false })
            {
                _localApiProcess.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore cleanup errors on exit.
        }
        finally
        {
            _localApiProcess?.Dispose();
        }

        base.OnExit(e);
    }

    private void DamBaoApiDangChay()
    {
        if (!Uri.TryCreate(ApiClient.Instance.BaseUrl, UriKind.Absolute, out Uri? apiUri))
        {
            return;
        }

        if (!apiUri.IsLoopback || KiemTraCongDangMo(apiUri.Host, apiUri.Port))
        {
            return;
        }

        string? rootDir = TimThuMucGocDuAn();
        if (rootDir is null)
        {
            return;
        }

        string apiDir = Path.Combine(rootDir, "Api");
        string apiCsproj = Path.Combine(apiDir, "Api.csproj");
        if (!File.Exists(apiCsproj))
        {
            return;
        }

        // Prefer built Seafood.Api.exe so startup is fast and doesn't lock/rebuild under VS.
        string? apiExe = new[]
        {
            Path.Combine(apiDir, "bin", "Debug", "net8.0", "Seafood.Api.exe"),
            Path.Combine(apiDir, "bin", "Release", "net8.0", "Seafood.Api.exe")
        }.FirstOrDefault(File.Exists);

        string baseUrl = apiUri.GetLeftPart(UriPartial.Authority);
        int currentPid = Environment.ProcessId;
        ProcessStartInfo psi = apiExe is not null
            ? new ProcessStartInfo
            {
                FileName = apiExe,
                Arguments = $"--urls {baseUrl} --parent-pid {currentPid}",
                WorkingDirectory = apiDir
            }
            : new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"run --project \"{apiCsproj}\" --no-launch-profile --urls {baseUrl} -- --parent-pid {currentPid}",
                WorkingDirectory = apiDir
            };

        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WindowStyle = ProcessWindowStyle.Hidden;
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

        try
        {
            _localApiProcess = Process.Start(psi);
            if (_localApiProcess is null)
            {
                return;
            }

            DateTime deadline = DateTime.UtcNow.AddSeconds(8);
            while (DateTime.UtcNow < deadline && !_localApiProcess.HasExited)
            {
                if (KiemTraCongDangMo(apiUri.Host, apiUri.Port))
                {
                    break;
                }

                Thread.Sleep(150);
            }
        }
        catch
        {
            // Keep GUI startup resilient; login window will show connection message if API failed.
        }
    }

    private static bool KiemTraCongDangMo(string host, int port)
    {
        try
        {
            using TcpClient client = new();
            IAsyncResult ar = client.BeginConnect(host, port, null, null);
            return ar.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(250)) && client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static string? TimThuMucGocDuAn()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "seafood-digital-manager.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private void MoManHinhDangNhapVaChinh()
    {
        while (true)
        {
            winDangNhap loginWin = new();
            if (loginWin.ShowDialog() != true || !SessionContext.IsAuthenticated)
            {
                Shutdown();
                return;
            }

            bool yeuCauDangXuat = false;
            MainWindow mainWin = new();
            mainWin.DangXuatRequested += (_, _) =>
            {
                yeuCauDangXuat = true;
                SessionContext.Clear();
                KhoDuLieuChung.XoaTrangDuLieu();
                mainWin.Close();
            };

            MainWindow = mainWin;
            mainWin.ShowDialog();

            if (!yeuCauDangXuat)
            {
                Shutdown();
                return;
            }
        }
    }
}
