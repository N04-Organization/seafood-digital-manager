using System.Windows;
using System.Windows.Controls;

namespace GUI.Views;

public partial class ucBanHangPOS : UserControl
{
    public event EventHandler? QuayLaiQuanLyRequested;

    public ucBanHangPOS()
    {
        InitializeComponent();
    }

    private void btn_QuayLaiQuanLy_Click(object sender, RoutedEventArgs e)
    {
        QuayLaiQuanLyRequested?.Invoke(this, EventArgs.Empty);
    }
}
