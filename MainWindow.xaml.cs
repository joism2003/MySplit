using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using WinRT.Interop;

namespace App1
{
    public sealed partial class MainWindow : Window
    {
        readonly string basePath;
        readonly string usersFile;
        private Microsoft.UI.Windowing.AppWindow _appWindow;

        public MainWindow()
        {
            this.InitializeComponent();

            // --- CONFIGURACIÓN DE BARRA DE TÍTULO INTEGRADA ---
            IntPtr hWnd = WindowNative.GetWindowHandle(this);
            WindowId windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
            _appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                var titleBar = _appWindow.TitleBar;
                titleBar.ExtendsContentIntoTitleBar = true;

                // Usamos colores predefinidos (Transparent, Black, etc.)
                titleBar.ButtonBackgroundColor = Colors.Transparent;
                titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

                // Colores para cuando pasas el mouse por encima de los botones
                titleBar.ButtonHoverBackgroundColor = Colors.DimGray;
                titleBar.ButtonPressedBackgroundColor = Colors.Gray;

                // Color de los iconos
                titleBar.ButtonForegroundColor = Colors.White;
                titleBar.ButtonHoverForegroundColor = Colors.White;
                titleBar.ButtonInactiveForegroundColor = Colors.LightGray;
            }

            // Definimos el Border del XAML como el área de arrastre
            SetTitleBar(AppTitleBar);

            basePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "Gimnasio");

            Directory.CreateDirectory(basePath);
            usersFile = Path.Combine(basePath, "users.json");
        }

        #region Bloqueo de Espacios
        private void TxtUser_TextChanging(TextBox sender, TextBoxTextChangingEventArgs args)
        {
            int cursorPosition = sender.SelectionStart;
            if (sender.Text.Contains(" "))
            {
                sender.Text = sender.Text.Replace(" ", "");
                sender.SelectionStart = Math.Max(0, cursorPosition - 1);
            }
        }

        private void TxtPass_PasswordChanging(PasswordBox sender, PasswordBoxPasswordChangingEventArgs args)
        {
            if (sender.Password.Contains(" "))
            {
                sender.Password = sender.Password.Replace(" ", "");
            }
        }
        #endregion

        private List<UserAccount> LoadUsers()
        {
            if (!File.Exists(usersFile)) return new List<UserAccount>();
            try { return JsonSerializer.Deserialize<List<UserAccount>>(File.ReadAllText(usersFile)) ?? new List<UserAccount>(); }
            catch { return new List<UserAccount>(); }
        }

        private void SaveUsers(List<UserAccount> users)
        {
            File.WriteAllText(usersFile, JsonSerializer.Serialize(users, new JsonSerializerOptions { WriteIndented = true }));
        }

        private string? ValidarCampos(bool esRegistro)
        {
            string user = txtUser.Text.Trim();
            string pass = txtPass.Password;
            if (string.IsNullOrWhiteSpace(user)) return "El usuario no puede estar vacío.";
            if (user.Length < 3) return "El usuario debe tener al menos 3 caracteres.";
            if (string.IsNullOrWhiteSpace(pass)) return "La contraseña no puede estar vacía.";
            if (esRegistro && pass.Length < 4) return "La contraseña debe tener al menos 4 caracteres.";
            return null;
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            string? error = ValidarCampos(esRegistro: true);
            if (error != null) { MostrarError(error); return; }
            string user = txtUser.Text.Trim();
            var users = LoadUsers();
            if (users.Any(u => u.Username.Equals(user, StringComparison.OrdinalIgnoreCase))) { MostrarError("Ese usuario ya existe."); return; }
            users.Add(new UserAccount { Username = user, Password = txtPass.Password });
            SaveUsers(users);
            MostrarExito("¡Cuenta creada!");
            txtPass.Password = string.Empty;
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            string? error = ValidarCampos(esRegistro: false);
            if (error != null) { MostrarError(error); return; }
            string user = txtUser.Text.Trim();
            var users = LoadUsers();
            var cuenta = users.FirstOrDefault(u => u.Username.Equals(user, StringComparison.OrdinalIgnoreCase) && u.Password == txtPass.Password);
            if (cuenta == null) { MostrarError("Usuario o contraseña incorrectos."); return; }
            var win = new AppWindow(cuenta.Username, basePath);
            win.Activate();
            this.Close();
        }

        private void MostrarError(string msg)
        {
            txtMsg.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Red);
            txtMsg.Text = msg;
        }

        private void MostrarExito(string msg)
        {
            txtMsg.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Green);
            txtMsg.Text = msg;
        }
    }
}