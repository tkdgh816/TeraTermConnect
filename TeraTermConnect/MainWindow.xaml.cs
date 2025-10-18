using System.Windows;
using System.Windows.Input;

namespace TeraTermConnect
{
  public partial class MainWindow : Window
  {
    public MainWindow()
    {
      InitializeComponent();
    }

    private void PortTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
      var text = e.Text;
      if (PortTextBox.Text.Length >= 5)
        e.Handled = true;
      else
      {
        foreach (char c in text)
          if (!char.IsDigit(c))
            e.Handled = true;
      }
    }

    private void ConfigModeRadioButton_Checked(object sender, RoutedEventArgs e)
    {

    }

    private void MacroModeRadioButton_Checked(object sender, RoutedEventArgs e)
    {

    }
  }
}