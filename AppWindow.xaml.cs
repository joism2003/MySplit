using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Windows.System;
using WinRT.Interop;
using ClosedXML.Excel;
using Windows.Storage.Pickers;
using Windows.Storage;

namespace App1
{
    public sealed partial class AppWindow : Window
    {
        readonly string user;
        readonly string basePath;
        UserData currentData;
        HistorialItem? seleccionado;
        bool _cargando = false;
        private Microsoft.UI.Windowing.AppWindow _appWindow;

        // Nueva variable para rastrear categoría seleccionada
        private string _categoriaFiltro = "Todos";

        public AppWindow(string user, string basePath)
        {
            this.InitializeComponent();
            txtPeso.BeforeTextChanging += SoloNumerosPositivos_BeforeTextChanging;
            txtReps.BeforeTextChanging += SoloNumerosPositivos_BeforeTextChanging;
            txtSeries.BeforeTextChanging += SoloNumerosPositivos_BeforeTextChanging;


            IntPtr hWnd = WindowNative.GetWindowHandle(this);
            WindowId windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
            _appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                var titleBar = _appWindow.TitleBar;
                titleBar.ExtendsContentIntoTitleBar = true;
                titleBar.ButtonBackgroundColor = Colors.Transparent;
                titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
                titleBar.ButtonHoverBackgroundColor = Colors.DimGray;
                titleBar.ButtonPressedBackgroundColor = Colors.Gray;
                titleBar.ButtonForegroundColor = Colors.White;
            }
            SetTitleBar(AppTitleBar);

            this.user = user;
            this.basePath = basePath;

            txtInicialUsuario.Text = user.Substring(0, 1).ToUpper();
            txtUserWelcome.Text = $"Hola, {user}";

            txtSeries.BeforeTextChanging += BloquearEspacios_BeforeTextChanging;
            txtReps.BeforeTextChanging += BloquearEspacios_BeforeTextChanging;
            txtPeso.BeforeTextChanging += BloquearEspacios_BeforeTextChanging;

            txtSeries.KeyDown += BloquearCeroInicial_KeyDown;
            txtReps.KeyDown += BloquearCeroInicial_KeyDown;
            txtPeso.KeyDown += BloquearCeroInicial_KeyDown;

            txtEjercicio.BeforeTextChanging += (s, e) => {
                if (e.NewText.StartsWith(" ")) e.Cancel = true;
            };

            cmbEjercicio.SelectionChanged += cmbEjercicio_SelectionChanged;
            dpFecha.Date = DateTimeOffset.Now;

            currentData = Load();
            LoadCombos();
            RefrescarGridRegistros();
        }

        #region Validaciones de Teclado

        private void SoloNumerosPositivos_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
        {
            if (string.IsNullOrEmpty(args.NewText))
                return;

            foreach (char c in args.NewText)
            {
                if (!char.IsDigit(c))
                {
                    args.Cancel = true;
                    return;
                }
            }
        }

        private void BloquearEspacios_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
        {
            if (args.NewText.Contains(" ")) args.Cancel = true;
        }

        private void BloquearCeroInicial_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox.SelectionStart == 0 && (e.Key == VirtualKey.Number0 || e.Key == VirtualKey.NumberPad0))
                e.Handled = true;
        }
        #endregion

        #region Validación de Límites Mundiales
        private string? ValidarFormulario(out double peso, out int reps, out int series, out string categoria)
        {
            peso = 0; reps = 0; series = 0; categoria = string.Empty;

            if (cmbCategoria.SelectedItem == null) return "Selecciona una categoría.";
            categoria = ((ComboBoxItem)cmbCategoria.SelectedItem).Content.ToString()!;

            if (string.IsNullOrWhiteSpace(txtEjercicio.Text)) return "Indica el ejercicio.";

            DateTime fechaValidar = dpFecha.Date.DateTime.Date;
            if (fechaValidar < DateTime.Now.Date.AddDays(-3) || fechaValidar > DateTime.Now.Date)
                return "Fecha inválida (solo últimos 3 días).";

            string pesoRaw = txtPeso.Text.Trim().Replace(',', '.');
            if (pesoRaw.Length > 5) return "Entrada de peso demasiado larga.";

            if (!double.TryParse(pesoRaw, out peso) || peso <= 0)
                return "Indica un peso válido.";

            if (!int.TryParse(txtReps.Text.Trim(), out reps) || reps <= 0)
                return "Indica una cantidad de repeticiones válida.";

            string seriesRaw = txtSeries.Text.Trim();
            if (string.IsNullOrWhiteSpace(seriesRaw) || !int.TryParse(seriesRaw, out series) || series <= 0)
                return "Las series deben ser entre 1 y 99.";

            if (categoria == "Resistencia y Fuerza Funcional")
            {
                if (reps > 10507) return "¡Excede récord mundial de flexiones (10,507)!";
                if (peso > 100) return "El lastre parece excesivo (>100kg).";
            }
            else if (categoria == "Core")
            {
                if (reps > 601) return "Excede récord mundial de plancha (601 min).";
            }
            else
            {
                string catNorm = categoria.ToLower().Replace("í", "i");
                double limite = 600;
                if (catNorm.Contains("pecho")) limite = 355;
                else if (catNorm.Contains("pierna")) limite = 595;
                else if (catNorm.Contains("espalda")) limite = 510;
                else if (catNorm.Contains("hombro")) limite = 220;
                else if (catNorm.Contains("bicep")) limite = 114.5;
                if (peso > limite) return $"¡Excede récord mundial de {categoria} ({limite}kg)!";
            }

            return null;
        }
        #endregion
        #region Persistencia y Carga de Datos
        private string GetPath() => Path.Combine(basePath, user + ".json");

        private UserData Load()
        {
            if (!File.Exists(GetPath())) return new UserData { Username = user };
            try { return JsonSerializer.Deserialize<UserData>(File.ReadAllText(GetPath())) ?? new UserData { Username = user }; }
            catch { return new UserData { Username = user }; }
        }

        private void Save()
        {
            File.WriteAllText(GetPath(), JsonSerializer.Serialize(currentData, new JsonSerializerOptions { WriteIndented = true }));
            LoadCombos();
        }

        private void LoadCombos()
        {
            var lista = currentData.Registros.Select(x => x.Ejercicio).Distinct().OrderBy(x => x).ToList();
            _cargando = true;
            cmbEjercicio.ItemsSource = lista;
            _cargando = false;
        }

        // Aplica filtro de categoría + texto del buscador y actualiza el GridView
        private void RefrescarGridRegistros()
        {
            var query = currentData.Registros.AsEnumerable();

            // Filtro por categoría (chip)
            if (_categoriaFiltro != "Todos")
                query = query.Where(x => x.Categoria == _categoriaFiltro);

            // Filtro por texto del buscador
            string busqueda = txtBuscar.Text?.Trim().ToLower() ?? string.Empty;
            if (!string.IsNullOrEmpty(busqueda))
                query = query.Where(x => x.Ejercicio.ToLower().Contains(busqueda));

            var resultado = query.OrderByDescending(x => x.Fecha).ToList();

            if (!currentData.Registros.Any())
            {
                // No hay ningún dato en absoluto
                pnlSinDatos.Visibility = Visibility.Visible;
                pnlSinResultados.Visibility = Visibility.Collapsed;
                gridRegistros.Visibility = Visibility.Collapsed;
                gridRegistros.ItemsSource = null;
            }
            else if (!resultado.Any())
            {
                // Hay datos pero el filtro no encontró nada
                pnlSinDatos.Visibility = Visibility.Collapsed;
                pnlSinResultados.Visibility = Visibility.Visible;
                gridRegistros.Visibility = Visibility.Collapsed;
                gridRegistros.ItemsSource = null;
            }
            else
            {
                // Hay resultados
                pnlSinDatos.Visibility = Visibility.Collapsed;
                pnlSinResultados.Visibility = Visibility.Collapsed;
                gridRegistros.Visibility = Visibility.Visible;
                gridRegistros.ItemsSource = resultado;
            }
        }

        private void LoadData()
        {
            if (_cargando) return;

            // =========================
            // GRAFICA 1 (PROGRESO PESO)
            // SOLO:
            // - ejercicio
            // - desde
            // - hasta
            // =========================

            bool hayEjercicio = cmbEjercicio.SelectedItem != null;

            bool fechasValidas =
                dpInicio.Date.Date <= dpFin.Date.Date;

            if (hayEjercicio && fechasValidas)
            {
                var query = currentData.Registros.AsEnumerable();

                string ejercicio = cmbEjercicio.SelectedItem!.ToString()!;

                DateTime inicio = dpInicio.Date.Date;
                DateTime fin = dpFin.Date.Date.AddDays(1);

                query = query.Where(x =>
                    x.Ejercicio == ejercicio &&
                    x.Fecha >= inicio &&
                    x.Fecha < fin);

                var filtrado = query
                    .OrderBy(x => x.Fecha)
                    .ToList();

                txtRango.Text =
                    $"Período: {dpInicio.Date:dd/MM/yyyy} - {dpFin.Date:dd/MM/yyyy}";

                txtPR.Text = filtrado.Any()
                    ? $"{filtrado.Max(x => x.Peso)} kg"
                    : "—";

                txtEjercicios.Text = filtrado.Count.ToString();

                if (filtrado.Any())
                {
                    var mejor = filtrado
                        .OrderByDescending(x => x.Peso)
                        .First();

                    var peor = filtrado
                        .OrderBy(x => x.Peso)
                        .First();

                    txtMejorDia.Text = mejor.Fecha.ToString("dd/MM");
                    txtPeorDia.Text = peor.Fecha.ToString("dd/MM");

                    txtChartAviso.Visibility = Visibility.Collapsed;

                    UpdateChart(filtrado);
                }
                else
                {
                    txtPR.Text = "—";
                    txtEjercicios.Text = "0";
                    txtMejorDia.Text = "—";
                    txtPeorDia.Text = "—";

                    txtChartAviso.Visibility = Visibility.Visible;

                    chartProgreso.ItemsSource = null;
                }
            }
            else
            {
                txtRango.Text = "Selecciona ejercicio y rango.";

                txtPR.Text = "—";
                txtEjercicios.Text = "0";
                txtMejorDia.Text = "—";
                txtPeorDia.Text = "—";

                txtChartAviso.Visibility = Visibility.Visible;

                chartProgreso.ItemsSource = null;
            }

            // =========================
            // GRAFICA 2 (CATEGORIAS)
            // SOLO:
            // calendar
            // =========================

            if (calendar.Date != null)
            {
                DateTime dia = calendar.Date.Value.Date;

                var datosDia = currentData.Registros
                    .Where(x => x.Fecha.Date == dia)
                    .OrderBy(x => x.Categoria)
                    .ToList();

                gridDia.ItemsSource = datosDia;

                UpdateCategoriasChart(datosDia);
            }
            else
            {
                gridDia.ItemsSource = null;
                chartCategorias.ItemsSource = null;
            }
        }

        private void UpdateChart(List<HistorialItem> datos)
        {
            var porDia = datos
                .GroupBy(x => x.Fecha.Date)
                .Select(g => new
                {
                    Fecha = g.Key,
                    Peso = g.Max(x => x.Peso)
                })
                .OrderBy(x => x.Fecha)
                .ToList();

            double max = porDia.Any()
                ? porDia.Max(x => x.Peso)
                : 1;

            chartProgreso.ItemsSource = porDia.Select(x => new StackPanel
            {
                Width = 60,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Bottom,

                Children =
        {
            new Border
            {
                Height = x.Peso * 140.0 / max,
                Width = 34,
                Background = new SolidColorBrush(Colors.Gold),
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Center
            },

            new TextBlock
            {
                Text = $"{x.Peso} kg",
                FontSize = 10,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0,4,0,0)
            },

            new TextBlock
            {
                Text = x.Fecha.ToString("dd/MM"),
                FontSize = 9,
                Foreground = new SolidColorBrush(Colors.Gray),
                HorizontalAlignment = HorizontalAlignment.Center
            }
        }
            }).ToList();
        }

        private void UpdateCategoriasChart(List<HistorialItem> datos)
        {
            var agrupado = datos
                .GroupBy(x => x.Categoria)
                .Select(g => new
                {
                    Categoria = g.Key,
                    Cantidad = g.Count()
                })
                .OrderByDescending(x => x.Cantidad)
                .ToList();

            int max = agrupado.Any() ? agrupado.Max(x => x.Cantidad) : 1;

            chartCategorias.ItemsSource = agrupado.Select(x => new StackPanel
            {
                Width = 55,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(4, 0, 4, 0),

                Children =
        {
            new Border
            {
                Height = x.Cantidad * 140.0 / max,
                Background = new SolidColorBrush(Colors.DodgerBlue),
                CornerRadius = new CornerRadius(4)
            },

            new TextBlock
            {
                Text = x.Cantidad.ToString(),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = new SolidColorBrush(Colors.White)
            },

            new TextBlock
            {
                Text = x.Categoria,
                FontSize = 10,
                TextWrapping = TextWrapping.Wrap,
                Width = 50,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = new SolidColorBrush(Colors.Gray)
            }
        }
            }).ToList();
        }

        #endregion

        #region Eventos de Botones
        private void Guardar_Click(object sender, RoutedEventArgs e)
        {
            string? error = ValidarFormulario(out double peso, out int reps, out int series, out string categoria);
            if (error != null) { MostrarErrorForm(error); return; }

            currentData.Registros.Add(new HistorialItem
            {
                Categoria = categoria,
                Ejercicio = txtEjercicio.Text.Trim(),
                Peso = peso,
                Reps = reps,
                Series = series,
                Fecha = dpFecha.Date.DateTime
            });

            Save(); LoadData(); RefrescarGridRegistros(); LimpiarFormulario();
        }

        private void Editar_Click(object sender, RoutedEventArgs e)
        {
            if (seleccionado == null) return;
            string? error = ValidarFormulario(out double peso, out int reps, out int series, out string categoria);
            if (error != null) { MostrarErrorForm(error); return; }

            seleccionado.Categoria = categoria;
            seleccionado.Ejercicio = txtEjercicio.Text.Trim();
            seleccionado.Peso = peso;
            seleccionado.Reps = reps;
            seleccionado.Series = series;
            seleccionado.Fecha = dpFecha.Date.DateTime;

            Save(); LoadData(); RefrescarGridRegistros();
        }

        private void Eliminar_Click(object sender, RoutedEventArgs e)
        {
            if (seleccionado == null) return;
            currentData.Registros.RemoveAll(x => x.Id == seleccionado.Id);
            seleccionado = null;
            Save(); LoadData(); RefrescarGridRegistros(); LimpiarFormulario();
        }

        private void NavPrincipal_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            var item = args.SelectedItem as NavigationViewItem;
            if (item == null) return;
            if (item.Tag.ToString() == "Registro")
            {
                GridRegistro.Visibility = Visibility.Visible;
                GridDashboard.Visibility = Visibility.Collapsed;
            }
            else
            {
                GridRegistro.Visibility = Visibility.Collapsed;
                GridDashboard.Visibility = Visibility.Visible;
            }
        }

        // Nuevo: al seleccionar tarjeta del GridView llena el formulario
        private void gridRegistros_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (gridRegistros.SelectedItem is HistorialItem s)
            {
                seleccionado = s;
                txtEjercicio.Text = s.Ejercicio;
                txtPeso.Text = s.Peso.ToString();
                txtReps.Text = s.Reps.ToString();
                txtSeries.Text = s.Series.ToString();
                dpFecha.Date = s.Fecha;
                foreach (ComboBoxItem item in cmbCategoria.Items)
                    if (item.Content.ToString() == s.Categoria) { cmbCategoria.SelectedItem = item; break; }
            }
        }

        // Nuevo: chips de categoría
        private void ChipCategoria_Click(object sender, RoutedEventArgs e)
        {
            // Desmarcar todos los chips
            foreach (var child in pnlCategorias.Children)
            {
                if (child is ToggleButton tb)
                    tb.IsChecked = false;
            }

            // Marcar solo el tocado y guardar filtro
            var chip = sender as ToggleButton;
            chip!.IsChecked = true;
            _categoriaFiltro = chip.Tag?.ToString() ?? "Todos";

            RefrescarGridRegistros();
        }

        // Nuevo: buscador en tiempo real
        private void txtBuscar_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            RefrescarGridRegistros();
        }

        private void calendar_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
        {
            LoadData();
        }

        private void LimpiarFiltros_Click(object sender, RoutedEventArgs e)
        {
            _cargando = true;

            cmbEjercicio.SelectedItem = null;

            dpInicio.Date = DateTimeOffset.Now;
            dpFin.Date = DateTimeOffset.Now;

            calendar.Date = null;

            gridDia.ItemsSource = null;

            chartProgreso.ItemsSource = null;
            chartCategorias.ItemsSource = null;

            txtPR.Text = "—";
            txtEjercicios.Text = "0";
            txtMejorDia.Text = "—";
            txtPeorDia.Text = "—";

            txtChartAviso.Visibility = Visibility.Visible;

            txtRango.Text = "Selecciona un filtro.";

            _cargando = false;
        }

        private async void ExportarExcel_Click(object sender, RoutedEventArgs e)
        {
            if (!currentData.Registros.Any())
                return;

            var savePicker = new FileSavePicker();

            IntPtr hwnd = WindowNative.GetWindowHandle(this);
            InitializeWithWindow.Initialize(savePicker, hwnd);

            savePicker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            savePicker.FileTypeChoices.Add("Excel", new List<string>() { ".xlsx" });

            savePicker.SuggestedFileName =
                $"GymTracker_{DateTime.Now:ddMMyyyy}";

            StorageFile file = await savePicker.PickSaveFileAsync();

            if (file == null)
                return;

            using var workbook = new XLWorkbook();

            var ws = workbook.Worksheets.Add("Dashboard");

            // TITULOS
            ws.Cell(1, 1).Value = "Categoria";
            ws.Cell(1, 2).Value = "Ejercicio";
            ws.Cell(1, 3).Value = "Peso";
            ws.Cell(1, 4).Value = "Reps";
            ws.Cell(1, 5).Value = "Series";
            ws.Cell(1, 6).Value = "Fecha";

            // ESTILO HEADER
            var header = ws.Range(1, 1, 1, 6);

            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.Gold;

            // DATOS
            int fila = 2;

            foreach (var item in currentData.Registros
                         .OrderByDescending(x => x.Fecha))
            {
                ws.Cell(fila, 1).Value = item.Categoria;
                ws.Cell(fila, 2).Value = item.Ejercicio;
                ws.Cell(fila, 3).Value = item.Peso;
                ws.Cell(fila, 4).Value = item.Reps;
                ws.Cell(fila, 5).Value = item.Series;
                ws.Cell(fila, 6).Value = item.Fecha.ToString("dd/MM/yyyy");

                fila++;
            }

            ws.Columns().AdjustToContents();

            using Stream stream = await file.OpenStreamForWriteAsync();

            workbook.SaveAs(stream);
        }

        private void dpInicio_DateChanged(object sender, DatePickerValueChangedEventArgs e) => LoadData();
        private void dpFin_DateChanged(object sender, DatePickerValueChangedEventArgs e) => LoadData();
        private void cmbEjercicio_SelectionChanged(object sender, SelectionChangedEventArgs e) => LoadData();

        private void MostrarErrorForm(string msg) => txtFormMsg.Text = msg;

        private void CerrarSesion_Click(object sender, RoutedEventArgs e)
        {
            new MainWindow().Activate();
            this.Close();
        }

        private void LimpiarFormulario()
        {
            txtEjercicio.Text = txtPeso.Text = txtReps.Text = txtSeries.Text = string.Empty;
            cmbCategoria.SelectedItem = null;
            dpFecha.Date = DateTimeOffset.Now;
            seleccionado = null;
            txtFormMsg.Text = string.Empty;
        }
        #endregion
    }
}