using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace LeonidaEditor.Views;

public partial class StepIndicator : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(StepIndicator));

    public StepIndicator() => InitializeComponent();

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }
}
