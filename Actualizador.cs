using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MamaYoutubeMp3;

/// <summary>
/// Actualización automática por GitHub Releases (como Chuletitas, pero con GitHub).
/// Al arrancar, pregunta a GitHub si hay una versión más nueva. Si no hay
/// internet o GitHub falla, NO muestra nada y el programa sigue normal.
/// </summary>
public static class Actualizador
{
    /// <summary>Comprueba en segundo plano si hay versión nueva. Nunca bloquea el arranque.</summary>
    public static void ComprobarEnSegundoPlano(Form ventana, Action<string> mostrarEstado)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var (hayNueva, urlDescarga, versionNueva) = await BuscarActualizacionAsync();
                if (!hayNueva || string.IsNullOrEmpty(urlDescarga))
                    return;
                ventana.BeginInvoke((Action)(() =>
                {
                    if (PreguntarActualizar(ventana, versionNueva))
                        _ = InstalarActualizacionAsync(urlDescarga, versionNueva, mostrarEstado);
                }));
            }
            catch (Exception)
            {
                // Sin internet o GitHub falló: silencio total, sigue normal.
            }
        });
    }

    private static async Task<(bool hayNueva, string? url, string version)> BuscarActualizacionAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MamaYoutubeMp3/" + Config.VersionActual);
        var urlApi = $"https://api.github.com/repos/{Config.DuenoGitHub}/{Config.RepoGitHub}/releases/latest";
        using var respuesta = await http.GetAsync(urlApi);
        if (!respuesta.IsSuccessStatusCode)
            return (false, null, "");

        var json = await respuesta.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;

        var tag = raiz.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
        var versionNueva = tag.TrimStart('v', 'V');
        if (!Version.TryParse(versionNueva, out var nueva))
            return (false, null, "");
        var actual = ObtenerVersionInstalada();
        if (actual is null || nueva <= actual)
            return (false, null, "");

        string? descarga = null;
        if (raiz.TryGetProperty("assets", out var assets))
        {
            foreach (var a in assets.EnumerateArray())
            {
                var nombre = a.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (nombre == Config.NombreAssetActualizacion)
                {
                    descarga = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    break;
                }
            }
        }
        if (string.IsNullOrEmpty(descarga))
            return (false, null, "");
        return (true, descarga, versionNueva);
    }

    /// <summary>Aviso EN GRANDE: ¿la instalo? Devuelve true si la mamá (o Rick) dice que sí.</summary>
    private static bool PreguntarActualizar(Form ventana, string versionNueva)
    {
        using var dialogo = new Form
        {
            Text = "Actualización",
            Width = 700,
            Height = 380,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
        };
        var etiqueta = new Label
        {
            Text = $"Hay una versión nueva del programa (versión {versionNueva}). ¿La instalo?",
            Font = new Font("Segoe UI", 22F, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 150,
            TextAlign = ContentAlignment.MiddleCenter,
        };
        var btnSi = new Button
        {
            Text = "SÍ, ACTUALIZAR",
            Font = new Font("Segoe UI", 24F, FontStyle.Bold),
            BackColor = Color.FromArgb(0, 168, 60),
            ForeColor = Color.White,
            Dock = DockStyle.Top,
            Height = 90,
            DialogResult = DialogResult.Yes,
        };
        var btnNo = new Button
        {
            Text = "Ahora no",
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 70,
            DialogResult = DialogResult.No,
        };
        // Con Dock=Top, el último que se añade queda arriba.
        dialogo.Controls.Add(btnNo);
        dialogo.Controls.Add(btnSi);
        dialogo.Controls.Add(etiqueta);
        dialogo.AcceptButton = btnSi;
        dialogo.CancelButton = btnNo;
        return dialogo.ShowDialog(ventana) == DialogResult.Yes;
    }

    private static Version? ObtenerVersionInstalada()
    {
        if (!Version.TryParse(Config.VersionActual, out var actual))
            return null;
        try
        {
            var ruta = Path.Combine(AppContext.BaseDirectory, Config.ArchivoVersionInstalada);
            if (File.Exists(ruta))
            {
                var texto = File.ReadAllText(ruta).Trim();
                if (Version.TryParse(texto, out var instalada) && instalada > actual)
                    return instalada;
            }
        }
        catch (Exception)
        {
            // Si no se puede leer el archivo auxiliar, se usa Config.VersionActual.
        }
        return actual;
    }

    private static async Task DescomprimirEntradasBrotliAsync(string carpeta)
    {
        foreach (var archivoBr in Directory.EnumerateFiles(carpeta, "*.br", SearchOption.AllDirectories))
        {
            var destino = archivoBr[..^3];
            if (string.IsNullOrEmpty(destino))
                continue;
            await using (var entrada = File.OpenRead(archivoBr))
            await using (var brotli = new BrotliStream(entrada, CompressionMode.Decompress))
            await using (var salida = File.Create(destino))
            {
                await brotli.CopyToAsync(salida);
            }
            File.Delete(archivoBr);
        }
    }

    private static async Task InstalarActualizacionAsync(string urlDescarga, string versionNueva, Action<string> mostrarEstado)
    {
        try
        {
            mostrarEstado("Descargando la actualización...");
            var carpetaTemp = Path.Combine(Path.GetTempPath(), "MamaYouTubeMP3-actualizacion");
            var rutaZip = Path.Combine(Path.GetTempPath(), Config.NombreAssetActualizacion);
            if (Directory.Exists(carpetaTemp))
                Directory.Delete(carpetaTemp, true);
            if (File.Exists(rutaZip))
                File.Delete(rutaZip);

            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("MamaYoutubeMp3/" + Config.VersionActual);
                using var resp = await http.GetAsync(urlDescarga, HttpCompletionOption.ResponseHeadersRead);
                resp.EnsureSuccessStatusCode();
                await using var origen = await resp.Content.ReadAsStreamAsync();
                await using var destino = new FileStream(rutaZip, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await origen.CopyToAsync(destino);
            }

            ZipFile.ExtractToDirectory(rutaZip, carpetaTemp);
            await DescomprimirEntradasBrotliAsync(carpetaTemp);
            await File.WriteAllTextAsync(Path.Combine(carpetaTemp, Config.ArchivoVersionInstalada), versionNueva);

            var carpetaApp = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var rutaExe = Path.Combine(carpetaApp, Config.NombreExe);
            var rutaBat = Path.Combine(Path.GetTempPath(), "actualizar-mama.bat");
            var pid = Environment.ProcessId;
            var bat = "@echo off\r\n"
                + ":esperar\r\n"
                + $"tasklist /FI \"PID eq {pid}\" 2>NUL | find /I \"{pid}\" >NUL\r\n"
                + "if not errorlevel 1 ( timeout /t 1 /nobreak >NUL & goto esperar )\r\n"
                + $"xcopy /Y /E \"{carpetaTemp}\\*\" \"{carpetaApp}\"\r\n"
                + $"rmdir /S /Q \"{carpetaTemp}\"\r\n"
                + $"del \"{rutaZip}\"\r\n"
                + $"start \"\" \"{rutaExe}\"\r\n"
                + "del \"%~f0\"\r\n";
            await File.WriteAllTextAsync(rutaBat, bat);

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c \"" + rutaBat + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            Application.Exit();
        }
        catch (Exception)
        {
            mostrarEstado("No se pudo actualizar, inténtalo luego.");
        }
    }
}
