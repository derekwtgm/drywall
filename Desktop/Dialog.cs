using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Drywall;

sealed class Dialog : Window
{
    readonly StackPanel fields = new();
    readonly TextBlock error = new() { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new(4) };
    readonly Button confirm;
    public Dialog(Window owner, string title, string label = "Save", int width = 480)
    {
        Title = title; Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = width; MaxHeight = Math.Min(SystemParameters.WorkArea.Height - 30, 850);
        SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        FontSize = 14; Foreground = (Brush)FindResource("Navy");
        var pane = new DockPanel { Margin = new(22, 16, 22, 18) };
        Content = pane;
        var header = new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 12) };
        DockPanel.SetDock(header, Dock.Top); pane.Children.Add(header);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom); pane.Children.Add(buttons);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true });
        confirm = new() { Content = label, IsDefault = true, Style = (Style)FindResource("Primary") };
        buttons.Children.Add(confirm);
        DockPanel.SetDock(error, Dock.Bottom); pane.Children.Add(error);
        pane.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = fields });
        fields.Margin = new(1, 0, 10, 0);
    }
    public void Add(UIElement item) => fields.Children.Add(item);
    public TextBlock Note(string label)
    {
        var text = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, Margin = new(0, 4, 0, 4), Foreground = (Brush)FindResource("Grey") };
        Add(text); return text;
    }
    public TextBox Field(string label, object? value = null, int max = 90)
    {
        Note(label);
        var box = new TextBox { Text = value?.ToString() ?? "", MaxLength = max };
        Add(box); return box;
    }
    // A length in any accepted form (8' 6", 8-6, 8.5, 2.6 m). A live line under the box
    // shows how the text was read in both systems. If the box still holds the value
    // it was opened with, the exact stored value is kept, so displaying a decimal
    // as feet-and-inches never changes it by rounding.
    public TextBox LengthField(string label, decimal? value, UnitSystem units)
    {
        Note(label + (units == UnitSystem.Metric ? "  •  metres, or 8' 6\"" : "  •  e.g. 8' 6\", 8-6, 8.5 or 2.6 m"));
        string shown = value is decimal v ? Units.Length(v, units) : "";
        var box = new TextBox { Text = shown, MaxLength = 40, Tag = new Remembered(shown, value, units) };
        Add(box);
        var echo = new TextBlock { Margin = new(2, 1, 0, 4), FontSize = 12, Foreground = (Brush)FindResource("Grey") };
        Add(echo);
        void Show()
        {
            try
            {
                var feet = Length(box);
                echo.Text = "= " + Units.Length(feet, UnitSystem.Imperial) + "   (" + Units.Length(feet, UnitSystem.Metric) + ")";
            }
            catch (Exception ex) { echo.Text = box.Text.Trim().Length == 0 ? "" : ex.Message; }
        }
        box.TextChanged += (_, _) => Show(); Show();
        return box;
    }
    sealed record Remembered(string Shown, decimal? Value, UnitSystem Units);
    public static decimal Length(TextBox box)
    {
        var r = (Remembered)box.Tag;
        if (box.Text == r.Shown && r.Value is decimal v) return v;
        return Units.Parse(box.Text, r.Units);
    }
    public ComboBox Choice(string label, int selected, params string[] options)
    {
        Note(label);
        var box = new ComboBox { ItemsSource = options, SelectedIndex = selected }; Add(box); return box;
    }
    public bool Run(Action save)
    {
        confirm.Click += (_, _) =>
        {
            try { save(); DialogResult = true; }
            catch (Exception ex) { error.Text = ex.Message; }
        };
        return ShowDialog() == true;
    }
    public static decimal Number(TextBox box)
    {
        Rules.Require(decimal.TryParse(box.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n),
            "Enter a non-negative number using a decimal point. Use decimal feet for dimensions.");
        return n;
    }
    public static decimal? Optional(TextBox box) => string.IsNullOrWhiteSpace(box.Text) ? null : Number(box);
    public static int Integer(TextBox box)
    {
        Rules.Require(int.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n), "Enter a whole number.");
        return n;
    }
}
