using System.Windows;

namespace LeonidaEditor.Views;

public partial class ModShopWindow : Window
{
    public ModShopWindow()
    {
        InitializeComponent();
    }

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
