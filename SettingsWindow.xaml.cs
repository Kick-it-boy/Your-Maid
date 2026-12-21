using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    public partial class SettingsWindow : Window
    {
        public SettingsWindow()
        {
            InitializeComponent();
            LanguageChoice.SelectedIndex = (int)Preferences.Language;
            Large.IsChecked = Preferences.LargeText;
            Eco.IsChecked = Preferences.Mode == Performance.Eco;
            Balanced.IsChecked = Preferences.Mode == Performance.Balanced;
            High.IsChecked = Preferences.Mode == Performance.High;
        }

        private void PreviewGreeting(object sender, SelectionChangedEventArgs e)
        {
            Sample.Text = L10n.Get("Pet", (AppLanguage)LanguageChoice.SelectedIndex);
        }

        private void Save(object sender, RoutedEventArgs e)
        {
            var mode = Eco.IsChecked == true ? Performance.Eco :
                High.IsChecked == true ? Performance.High : Performance.Balanced;
            try
            {
                Preferences.Save(mode, (AppLanguage)LanguageChoice.SelectedIndex, Large.IsChecked == true);
                DialogResult = true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, L10n.Get("SaveError"), L10n.Get("SettingsTitle"));
            }
        }
    }
}
