using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MamaYoutubeMp3;

/// <summary>
/// La ventana ES YouTube: WebView2 a pantalla completa. El botón de descarga
/// va INYECTADO dentro de la página, junto a "Me gusta / Compartir", con el
/// estilo de los botones de YouTube. Abajo, una franja fina con el estado
/// en letras grandes. Si YouTube cambia y el botón no aparece, se muestra
/// una píldora flotante pequeña abajo a la derecha con el botón verde
/// "DESCARGAR MP3" (y una ✕ para cerrarla).
/// </summary>
public partial class Form1 : Form
{
    private readonly WebView2 _webView = new();
    private readonly Label _lblEstado = new();
    private readonly ProgressBar _barra = new();

    // Píldora de respaldo (solo aparece si el botón inyectado no se pudo poner).
    private readonly Panel _pildoraRespaldo = new();
    private readonly Button _btnRespaldo = new();
    private readonly Button _btnCerrarPildora = new();
    private readonly System.Windows.Forms.Timer _temporizadorRespaldo = new();

    private bool _ocupado;
    private bool _botonOk;
    private int _segundosSinBoton;
    private bool _pildoraCerradaPorUsuario;
    private string _ytDlp = "";
    private string _ffmpeg = "";
    private string _configCarpeta = "";

    // JavaScript que pone el botón "Descargar MP3" junto a Me gusta / Compartir.
    // Se registra UNA SOLA VEZ con AddScriptToExecuteOnDocumentCreatedAsync:
    // el navegador lo ejecuta en cada documento nuevo, y dentro de la página
    // los eventos de YouTube (yt-navigate-finish, yt-page-data-updated),
    // el MutationObserver y el intervalo lo vuelven a poner cada vez que
    // YouTube re-renderiza la fila de acciones o cambia de video (SPA).
    //
    // Lecciones de la v1.0.0 (diagnóstico de Gemini, verificado en el código):
    // - Antes el script se re-ejecutaba en cada SourceChanged pero empezaba
    //   con "if (window.__mamaInstalado) return", así que en navegación SPA
    //   abortaba sin volver a avisar y el temporizador mostraba el respaldo
    //   aunque el botón existiera. Ahora el script vive en la página y los
    //   eventos de YouTube lo re-disparan; C# solo reinicia la vigilancia.
    // - Antes se aceptaba el primer '#top-level-buttons-computed' aunque
    //   fuera una copia oculta. Ahora solo valen contenedores VISIBLES
    //   (offsetParent no nulo y ancho mayor que 0) dentro de
    //   ytd-watch-metadata, y el botón se inserta DESPUÉS del bloque de
    //   Me gusta, no al final de la fila.
    private const string ScriptBoton = """
        (function () {
          if (window.__mamaInstalado) return;
          window.__mamaInstalado = true;
          var __mamaFaltaAvisada = false;

          function esVideo() { return location.pathname.indexOf('/watch') === 0; }

          function esVisible(el) {
            if (!el) return false;
            if (el.offsetParent === null) return false;
            var r = el.getBoundingClientRect();
            return r.width > 0 && r.height > 0;
          }

          function buscarContenedor() {
            var raices = [];
            var meta = document.querySelector('ytd-watch-metadata');
            if (meta) raices.push(meta);
            raices.push(document);
            var sels = ['#actions #top-level-buttons-computed', '#top-level-buttons-computed', 'yt-flexible-actions-view-model', '#actions-inner #menu ytd-menu-renderer'];
            for (var k = 0; k < raices.length; k++) {
              for (var i = 0; i < sels.length; i++) {
                var lista = raices[k].querySelectorAll(sels[i]);
                for (var j = 0; j < lista.length; j++) {
                  if (esVisible(lista[j])) return lista[j];
                }
              }
              var like = raices[k].querySelector('segmented-like-dislike-button-view-model');
              if (esVisible(like) && like.parentElement && esVisible(like.parentElement)) return like.parentElement;
            }
            return null;
          }

          function crearBoton() {
            var b = document.createElement('button');
            b.id = 'mama-descargar-mp3';
            b.type = 'button';
            b.setAttribute('aria-label', 'Descargar MP3');
            b.className = 'yt-spec-button-shape-next yt-spec-button-shape-next--tonal yt-spec-button-shape-next--mono yt-spec-button-shape-next--size-m yt-spec-button-shape-next--icon-leading';
            b.style.cssText = 'display:inline-flex;align-items:center;gap:8px;height:36px;padding:0 16px;margin-left:8px;border:0;border-radius:18px;background:var(--yt-spec-badge-chip-background, rgba(0,0,0,0.05));color:var(--yt-spec-text-primary, #0f0f0f);font-family:Roboto, Arial, sans-serif;font-size:14px;font-weight:500;cursor:pointer;white-space:nowrap;';
            b.innerHTML = '<svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v11m0 0l-4-4m4 4l4-4"/><path d="M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-2"/></svg><span>Descargar MP3</span>';
            b.addEventListener('click', function (e) {
              e.preventDefault(); e.stopPropagation();
              try { window.chrome.webview.postMessage('mama-descargar:' + location.href); } catch (err) {}
            });
            return b;
          }

          function avisarOk() {
            __mamaFaltaAvisada = false;
            try { window.chrome.webview.postMessage('mama-boton-ok'); } catch (err) {}
          }

          function avisarFalta() {
            if (__mamaFaltaAvisada) return;
            __mamaFaltaAvisada = true;
            try { window.chrome.webview.postMessage('mama-boton-missing'); } catch (err) {}
          }

          function inyectar() {
            if (!esVideo()) return false;
            var viejo = document.getElementById('mama-descargar-mp3');
            if (viejo) {
              if (esVisible(viejo)) { avisarOk(); return true; }
              viejo.remove();
            }
            var cont = buscarContenedor();
            if (!cont) { avisarFalta(); return false; }
            var boton = crearBoton();
            var like = cont.querySelector('segmented-like-dislike-button-view-model');
            if (esVisible(like)) {
              var despues = like;
              while (despues.parentElement !== cont) despues = despues.parentElement;
              cont.insertBefore(boton, despues.nextSibling);
            } else {
              cont.appendChild(boton);
            }
            avisarOk();
            return true;
          }

          var __mamaTemporizador = null;
          function inyectarConDebounce() {
            if (__mamaTemporizador) clearTimeout(__mamaTemporizador);
            __mamaTemporizador = setTimeout(inyectar, 300);
          }

          document.addEventListener('yt-navigate-finish', inyectarConDebounce);
          document.addEventListener('yt-page-data-updated', inyectarConDebounce);
          window.addEventListener('yt-navigate-finish', inyectarConDebounce);
          window.addEventListener('yt-page-data-updated', inyectarConDebounce);
          new MutationObserver(function () { inyectarConDebounce(); }).observe(document.documentElement, { childList: true, subtree: true });
          setInterval(inyectar, 1500);
          inyectar();
        })();
        """;

    public Form1()
    {
        Text = "YouTube con descarga MP3";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(900, 650);
        BackColor = Color.White;

        // Rutas: yt-dlp.exe y ffmpeg.exe van junto a este programa.
        var carpetaApp = AppContext.BaseDirectory;
        _ytDlp = Path.Combine(carpetaApp, "yt-dlp.exe");
        _ffmpeg = Path.Combine(carpetaApp, "ffmpeg.exe");
        _configCarpeta = Path.Combine(carpetaApp, "ultima-carpeta.txt");

        // ---- Píldora de respaldo (oculta salvo que el botón inyectado falle) ----
        // Pequeña y flotante abajo a la derecha, sobre el WebView2, 14 px por
        // encima de la franja inferior. Con ✕ para cerrarla.
        _btnRespaldo = new Button
        {
            Text = "⬇  DESCARGAR MP3",
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            Location = new Point(0, 0),
            Size = new Size(183, 42),
            BackColor = Color.FromArgb(0, 168, 60),
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
        };
        _btnRespaldo.FlatAppearance.BorderSize = 0;
        _btnRespaldo.Click += async (_, _) => await BotonDescargarAsync();

        _btnCerrarPildora = new Button
        {
            Text = "✕",
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            Location = new Point(183, 0),
            Size = new Size(32, 42),
            BackColor = Color.FromArgb(0, 140, 50),
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
        };
        _btnCerrarPildora.FlatAppearance.BorderSize = 0;
        _btnCerrarPildora.Click += (_, _) =>
        {
            _pildoraCerradaPorUsuario = true;
            _temporizadorRespaldo.Stop();
            _pildoraRespaldo.Visible = false;
        };

        _pildoraRespaldo = new Panel
        {
            Size = new Size(215, 42),
            BackColor = Color.FromArgb(0, 168, 60),
            Visible = false,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };
        _pildoraRespaldo.Region = RegionRedondeada(new Rectangle(0, 0, 215, 42), 21);
        _pildoraRespaldo.Controls.Add(_btnRespaldo);
        _pildoraRespaldo.Controls.Add(_btnCerrarPildora);

        // ---- YouTube embebido, toda la ventana ----
        _webView.Dock = DockStyle.Fill;

        // ---- Franja inferior: estado en letras grandes + progreso ----
        _lblEstado = new Label
        {
            Text = "Abriendo YouTube...",
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };

        _barra = new ProgressBar
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
        };

        var barraInferior = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 100,
            BackColor = Color.FromArgb(245, 245, 245),
            Padding = new Padding(12, 8, 12, 8),
        };
        barraInferior.Controls.Add(_lblEstado);
        barraInferior.Controls.Add(_barra);

        // La píldora se añade DESPUÉS del WebView2 para quedar por delante
        // de él en el orden Z. Al mostrarla se vuelve a llamar a BringToFront.
        Controls.Add(_webView);
        Controls.Add(barraInferior);
        Controls.Add(_pildoraRespaldo);
        _pildoraRespaldo.Location = new Point(
            ClientSize.Width - _pildoraRespaldo.Width - 14,
            ClientSize.Height - barraInferior.Height - 14 - _pildoraRespaldo.Height);

        // Temporizador que vigila si el botón inyectado apareció.
        _temporizadorRespaldo.Interval = 1000;
        _temporizadorRespaldo.Tick += (_, _) => RevisarBoton();

        Load += async (_, _) =>
        {
            await AlAbrirAsync();
            // Actualización automática por GitHub: en segundo plano, sin bloquear,
            // y si no hay internet no muestra nada.
            Actualizador.ComprobarEnSegundoPlano(this, MostrarEstado);
        };
    }

    private static Region RegionRedondeada(Rectangle rect, int radio)
    {
        var camino = new GraphicsPath();
        camino.AddArc(rect.X, rect.Y, radio * 2, radio * 2, 180, 90);
        camino.AddArc(rect.Right - radio * 2, rect.Y, radio * 2, radio * 2, 270, 90);
        camino.AddArc(rect.Right - radio * 2, rect.Bottom - radio * 2, radio * 2, radio * 2, 0, 90);
        camino.AddArc(rect.X, rect.Bottom - radio * 2, radio * 2, radio * 2, 90, 90);
        camino.CloseFigure();
        return new Region(camino);
    }

    private async Task AlAbrirAsync()
    {
        MostrarEstado("Abriendo YouTube...");
        try
        {
            await _webView.EnsureCoreWebView2Async();
            var web = _webView.CoreWebView2;
            web.WebMessageReceived += AlRecibirMensaje;
            // El script se registra UNA SOLA VEZ: el navegador lo ejecuta en
            // cada documento nuevo, y dentro de la página los eventos de
            // YouTube lo vuelven a disparar al cambiar de video.
            await web.AddScriptToExecuteOnDocumentCreatedAsync(ScriptBoton);
            // Al navegar, C# solo reinicia la vigilancia (no re-ejecuta nada).
            web.SourceChanged += (_, _) => ReiniciarVigilanciaBoton();
            web.NavigationCompleted += (_, _) => ReiniciarVigilanciaBoton();
            web.Navigate("https://www.youtube.com");
            MostrarEstado("Busca tu canción y aprieta el botón «Descargar MP3» junto a Me gusta.");
        }
        catch (Exception)
        {
            MostrarEstado("YouTube no se pudo abrir. Revisa el internet y vuelve a abrir el programa. Si sigue igual, pídele ayuda a Rick.");
        }
    }

    /// <summary>
    /// Al cambiar de página: olvidar el botón anterior, esconder la píldora
    /// y dar 10 segundos al botón inyectado para aparecer en el video nuevo.
    /// </summary>
    private void ReiniciarVigilanciaBoton()
    {
        _botonOk = false;
        _segundosSinBoton = 0;
        _pildoraCerradaPorUsuario = false;
        _pildoraRespaldo.Visible = false;
        _temporizadorRespaldo.Start();
    }

    /// <summary>Cada segundo: si estamos en un video y el botón no apareció en 10 s, muestra la píldora.</summary>
    private void RevisarBoton()
    {
        var url = _webView.Source?.ToString() ?? "";
        if (!EsPaginaDeVideo(url))
        {
            _temporizadorRespaldo.Stop();
            _pildoraRespaldo.Visible = false;
            return;
        }
        if (_botonOk)
        {
            _temporizadorRespaldo.Stop();
            _pildoraRespaldo.Visible = false;
            return;
        }
        _segundosSinBoton++;
        if (_segundosSinBoton < 10)
            return;
        _temporizadorRespaldo.Stop();
        MostrarPildora();
        MostrarEstado("El botón no apareció dentro de YouTube. Usa el botón verde flotante para descargar.");
    }

    private void MostrarPildora()
    {
        if (_pildoraCerradaPorUsuario)
            return;
        // El WebView2 es una ventana nativa: la píldora solo queda por
        // delante si se trae al frente al mostrarla.
        _pildoraRespaldo.BringToFront();
        _pildoraRespaldo.Visible = true;
    }

    private void AlRecibirMensaje(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var mensaje = e.TryGetWebMessageAsString();
        if (mensaje == "mama-boton-ok")
        {
            _botonOk = true;
            _pildoraRespaldo.Visible = false;
            return;
        }
        if (mensaje == "mama-boton-missing")
        {
            // El script no encontró dónde poner el botón (todavía): el
            // temporizador sigue contando y mostrará la píldora a los 10 s.
            _botonOk = false;
            return;
        }
        if (mensaje.StartsWith("mama-descargar:", StringComparison.Ordinal))
        {
            var url = mensaje["mama-descargar:".Length..];
            BeginInvoke((Action)(async () => await IniciarDescargaSiEsVideoAsync(url)));
        }
    }

    private async Task BotonDescargarAsync()
    {
        var url = _webView.Source?.ToString() ?? "";
        await IniciarDescargaSiEsVideoAsync(url);
    }

    private async Task IniciarDescargaSiEsVideoAsync(string url)
    {
        if (_ocupado)
            return;

        if (!EsPaginaDeVideo(url))
        {
            MostrarEstado("Abre primero el video que quieres descargar.");
            return;
        }

        if (!File.Exists(_ytDlp))
        {
            MostrarEstado("Falta el archivo yt-dlp.exe junto al programa. Pídele ayuda a Rick.");
            return;
        }

        _ocupado = true;
        _btnRespaldo.Enabled = false;
        try
        {
            await DescargarAsync(url);
        }
        finally
        {
            _ocupado = false;
            _btnRespaldo.Enabled = true;
        }
    }

    private static bool EsPaginaDeVideo(string url)
    {
        return url.Contains("youtube.com/watch", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtu.be/", StringComparison.OrdinalIgnoreCase);
    }

    private async Task DescargarAsync(string url)
    {
        // 1) Título del video para sugerir el nombre del archivo.
        MostrarEstado("Buscando el nombre de la canción...");
        PonerProgreso(-1); // indeterminado
        var titulo = await ObtenerTituloAsync(url) ?? "cancion";
        titulo = LimpiarNombreArchivo(titulo);

        // 2) Diálogo de guardar: ella elige dónde (su USB).
        string rutaElegida;
        using (var dialogo = new SaveFileDialog())
        {
            dialogo.Title = "¿Dónde guardo la canción?";
            dialogo.Filter = "Canciones MP3 (*.mp3)|*.mp3";
            dialogo.DefaultExt = "mp3";
            dialogo.AddExtension = true;
            dialogo.FileName = titulo;
            dialogo.OverwritePrompt = true;
            var ultima = LeerUltimaCarpeta();
            if (!string.IsNullOrEmpty(ultima) && Directory.Exists(ultima))
                dialogo.InitialDirectory = ultima;

            if (dialogo.ShowDialog(this) != DialogResult.OK)
            {
                MostrarEstado("Descarga cancelada. Busca otra canción cuando quieras.");
                PonerProgreso(0);
                return;
            }
            rutaElegida = dialogo.FileName;
        }

        // 3) Descarga con yt-dlp, mostrando el progreso.
        MostrarEstado("Descargando... 0%");
        PonerProgreso(0);
        var ok = await EjecutarDescargaAsync(url, rutaElegida);

        if (ok && File.Exists(rutaElegida))
        {
            GuardarUltimaCarpeta(Path.GetDirectoryName(rutaElegida) ?? "");
            PonerProgreso(100);
            MostrarEstado("¡Listo! Guardado en " + rutaElegida);
        }
        else
        {
            PonerProgreso(0);
            MostrarEstado("No se pudo descargar, revisa el internet.");
        }
    }

    private async Task<string?> ObtenerTituloAsync(string url)
    {
        try
        {
            var salida = await EjecutarProcesoAsync(_ytDlp,
                "--get-title --no-playlist --no-warnings " + EntreComillas(url), 20000);
            var titulo = (salida ?? "").Trim().Split('\n')[0].Trim();
            return string.IsNullOrEmpty(titulo) ? null : titulo;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<bool> EjecutarDescargaAsync(string url, string rutaDestino)
    {
        var args = "-x --audio-format mp3 --audio-quality 0 --no-playlist --no-warnings";
        if (File.Exists(_ffmpeg))
            args += " --ffmpeg-location " + EntreComillas(_ffmpeg);
        args += " -o " + EntreComillas(rutaDestino) + " " + EntreComillas(url);

        var proceso = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _ytDlp,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            },
            EnableRaisingEvents = true,
        };

        var porcentaje = new Regex(@"\[download\]\s+(\d+(?:\.\d+)?)%");
        void AlRecibirLinea(string? linea)
        {
            if (string.IsNullOrEmpty(linea))
                return;
            var m = porcentaje.Match(linea);
            if (m.Success && double.TryParse(m.Groups[1].Value,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var p))
            {
                PonerProgreso((int)Math.Round(p));
                MostrarEstado("Descargando... " + (int)Math.Round(p) + "%");
            }
            else if (linea.Contains("[ExtractAudio]"))
            {
                PonerProgreso(-1);
                MostrarEstado("Convirtiendo a MP3...");
            }
        }

        proceso.OutputDataReceived += (_, e) => AlRecibirLinea(e.Data);
        proceso.ErrorDataReceived += (_, e) => AlRecibirLinea(e.Data);

        try
        {
            proceso.Start();
            proceso.BeginOutputReadLine();
            proceso.BeginErrorReadLine();
            await proceso.WaitForExitAsync();
            return proceso.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            proceso.Dispose();
        }
    }

    /// <summary>Ejecuta un proceso y devuelve su salida estándar (o null si falla).</summary>
    private static async Task<string?> EjecutarProcesoAsync(string programa, string args, int tiempoMaxMs)
    {
        using var proceso = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = programa,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            },
        };
        proceso.Start();
        var salida = await proceso.StandardOutput.ReadToEndAsync();
        var terminado = await Task.Run(() => proceso.WaitForExit(tiempoMaxMs));
        if (!terminado)
        {
            try { proceso.Kill(); } catch (Exception) { }
            return null;
        }
        return proceso.ExitCode == 0 ? salida : null;
    }

    private static string EntreComillas(string texto) => "\"" + texto.Replace("\"", "") + "\"";

    private static string LimpiarNombreArchivo(string nombre)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            nombre = nombre.Replace(c, ' ');
        nombre = Regex.Replace(nombre.Trim(), @"\s+", " ");
        if (nombre.Length > 100)
            nombre = nombre[..100].Trim();
        return string.IsNullOrEmpty(nombre) ? "cancion" : nombre;
    }

    private string LeerUltimaCarpeta()
    {
        try
        {
            return File.Exists(_configCarpeta) ? File.ReadAllText(_configCarpeta).Trim() : "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    private void GuardarUltimaCarpeta(string carpeta)
    {
        try
        {
            if (!string.IsNullOrEmpty(carpeta))
                File.WriteAllText(_configCarpeta, carpeta);
        }
        catch (Exception)
        {
            // Si no se puede guardar la carpeta, no pasa nada: la próxima vez
            // simplemente no la recordará.
        }
    }

    private void MostrarEstado(string texto)
    {
        if (InvokeRequired)
        {
            BeginInvoke((Action)(() => _lblEstado.Text = texto));
            return;
        }
        _lblEstado.Text = texto;
    }

    /// <summary>Progreso de 0 a 100. Con -1 la barra queda girando (sin porcentaje).</summary>
    private void PonerProgreso(int porcentaje)
    {
        if (InvokeRequired)
        {
            BeginInvoke((Action)(() => PonerProgreso(porcentaje)));
            return;
        }
        if (porcentaje < 0)
        {
            _barra.Style = ProgressBarStyle.Marquee;
            return;
        }
        _barra.Style = ProgressBarStyle.Continuous;
        _barra.Value = Math.Clamp(porcentaje, 0, 100);
    }
}
