using System.Windows;
using System.Windows.Controls;

namespace LeonidaEditor.Views;

/// <summary>
/// <c>v:PageLayout.Fill="True"</c> on a page's column: it takes the whole width it's given, up to its MaxWidth, and
/// stays left-aligned. Plain <c>HorizontalAlignment="Left"</c> sizes the column to its content instead, so pages had
/// different widths (an empty Weapons page was narrower than Garage, and its cards jumped wider once a save opened).
/// </summary>
public static class PageLayout
{
    public static readonly DependencyProperty FillProperty = DependencyProperty.RegisterAttached(
        "Fill", typeof(bool), typeof(PageLayout), new PropertyMetadata(false, OnFillChanged));

    public static bool GetFill(DependencyObject element) => (bool)element.GetValue(FillProperty);

    public static void SetFill(DependencyObject element, bool value) => element.SetValue(FillProperty, value);

    private static void OnFillChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element && e.NewValue is true)
        {
            element.Loaded += (_, _) => Hook(element);
        }
    }

    private static void Hook(FrameworkElement element)
    {
        switch (element.Parent)
        {
            case ScrollViewer scroll:
                scroll.ScrollChanged += (_, _) => Fit(element, scroll.ViewportWidth);
                Fit(element, scroll.ViewportWidth);
                break;
            case FrameworkElement parent:
                parent.SizeChanged += (_, _) => Fit(element, parent.ActualWidth);
                Fit(element, parent.ActualWidth);
                break;
        }
    }

    private static void Fit(FrameworkElement element, double available)
    {
        if (available <= 0)
        {
            return;
        }
        var width = Math.Max(0, Math.Min(element.MaxWidth, available - element.Margin.Left - element.Margin.Right));
        if (Math.Abs(element.Width - width) > 0.5 || double.IsNaN(element.Width))
        {
            element.Width = width;
        }
    }
}
