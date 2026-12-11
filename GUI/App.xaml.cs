using System.Windows;
using GUI.BLL;
using GUI.Services;
using GUI.Views;

namespace GUI;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        MoManHinhDangNhapVaChinh();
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
