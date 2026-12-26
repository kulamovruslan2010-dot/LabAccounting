using System.Windows;

namespace LabAccounting.Views;

/// <summary>Простой диалог "вопрос + текстовое поле". Возвращает строку или null.</summary>
public partial class InputDialog : Window
{
    public InputDialog() => InitializeComponent();

    public static string Show(Window owner, string title, string prompt, string initial = "")
    {
        var dlg = new InputDialog { Owner = owner, Title = title };
        dlg.PromptText.Text = prompt;
        dlg.ValueBox.Text = initial ?? "";
        dlg.ValueBox.SelectAll();
        dlg.ValueBox.Focus();

        return dlg.ShowDialog() == true ? dlg.ValueBox.Text : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
