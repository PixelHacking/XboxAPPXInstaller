using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Management.Deployment;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace XboxAppxInstaller
{
    public sealed partial class MainPage : Page
    {
        private readonly PackageManager _packageManager = new PackageManager();

        public MainPage()
        {
            this.InitializeComponent();
            this.Loaded += MainPage_Loaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            ScanDirectory(FolderPathBox.Text);
            ScanButton.Focus(FocusState.Programmatic);
        }

        private void ScanButton_Click(object sender, RoutedEventArgs e)
        {
            ScanDirectory(FolderPathBox.Text);
        }

        private void ScanDirectory(string targetPath)
        {
            MainPackagesList.Items.Clear();
            DependenciesList.Items.Clear();

            if (string.IsNullOrWhiteSpace(targetPath) || !Directory.Exists(targetPath))
            {
                StatusText.Text = $"Cartella non trovata o non accessibile: {targetPath}. Verifica che la chiavetta/disco USB sia collegato e formattato NTFS/exFAT.";
                return;
            }

            try
            {
                var files = Directory.EnumerateFiles(targetPath, "*.*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".appx", StringComparison.OrdinalIgnoreCase)
                              || f.EndsWith(".appxbundle", StringComparison.OrdinalIgnoreCase)
                              || f.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)
                              || f.EndsWith(".msixbundle", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f)
                    .ToList();

                foreach (var file in files)
                {
                    MainPackagesList.Items.Add(file);
                    DependenciesList.Items.Add(file);
                }

                StatusText.Text = $"Trovati {files.Count} pacchetti in '{targetPath}'. Scegli il file principale, eventuali dipendenze e premi Installa.";
            }
            catch (UnauthorizedAccessException)
            {
                StatusText.Text = "Accesso negato alla cartella. Controlla i permessi di broadFileSystemAccess o il percorso USB.";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Errore durante la scansione: {ex.Message}";
            }
        }

        private async void InstallButton_Click(object sender, RoutedEventArgs e)
        {
            var mainPath = MainPackagesList.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(mainPath))
            {
                StatusText.Text = "Seleziona prima un pacchetto principale dalla lista 1.";
                return;
            }

            var depPaths = DependenciesList.SelectedItems
                .Cast<string>()
                .Where(p => !string.Equals(p, mainPath, StringComparison.OrdinalIgnoreCase))
                .ToList();

            ScanButton.IsEnabled = false;
            InstallButton.IsEnabled = false;
            StatusText.Text = $"Installazione in corso di: {Path.GetFileName(mainPath)}...";

            string result = await InstallAppxWithDependenciesAsync(mainPath, depPaths);

            StatusText.Text = result;
            ScanButton.IsEnabled = true;
            InstallButton.IsEnabled = true;
        }

        private async Task<string> InstallAppxWithDependenciesAsync(string mainAppxPath, IEnumerable<string> dependencyPaths)
        {
            var mainUri = new Uri(mainAppxPath);
            var depUris = (dependencyPaths ?? Enumerable.Empty<string>())
                .Where(File.Exists)
                .Select(p => new Uri(p))
                .ToList();

            var op = _packageManager.AddPackageAsync(mainUri, depUris, DeploymentOptions.None);
            var tcs = new TaskCompletionSource<string>();

            op.Completed = (info, status) =>
            {
                if (info.Status == Windows.Foundation.AsyncStatus.Completed)
                {
                    tcs.SetResult($"Installazione completata: {Path.GetFileName(mainAppxPath)}");
                }
                else if (info.Status == Windows.Foundation.AsyncStatus.Error)
                {
                    tcs.SetResult($"Errore ({info.ErrorCode.HResult}): {info.ExtendedErrorCode?.Message}");
                }
                else
                {
                    tcs.SetResult($"Stato operazione: {info.Status}");
                }
            };

            return await tcs.Task;
        }
    }
}
