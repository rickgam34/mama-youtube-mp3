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
    private readonly Panel _barraInferior = new();

    // Píldora de respaldo (solo aparece si el botón inyectado no se pudo poner).
    private readonly Panel _pildoraRespaldo = new();
    private readonly Button _btnRespaldo = new();
    private readonly Button _btnCerrarPildora = new();
    private readonly System.Windows.Forms.Timer _temporizadorRespaldo = new();

    private bool _ocupado;
    private bool _botonOk;
    private int _segundosSinBoton;
    private bool _pildoraCerradaPorUsuario;
    private string _claveVideoActual = "";
    private string _ytDlp = "";
    private string _ffmpeg = "";
    private string _configCarpeta = "";

    // JavaScript que pone el botón verde "Descargar MP3" junto a Me gusta / Compartir.
    // Se registra UNA SOLA VEZ con AddScriptToExecuteOnDocumentCreatedAsync y además
    // se expone window.__mamaInyectar para invocarlo desde NavigationCompleted en C#.
    //
    // Correcciones v1.0.2:
    // - Sin innerHTML (Trusted Types de YouTube lo bloquea): DOM y SVG creados
    //   únicamente con document.createElement, document.createElementNS y textContent.
    // - esVisible sin offsetParent: valida isConnected, getComputedStyle (display y
    //   visibility) y getBoundingClientRect (ancho y alto > 0).
    // - Botón verde distinguible (#00a83c), texto e icono blancos, redondeado y altura
    //   nativa (36 px), sin clases tonales de YouTube que pisen el color.
    // - inyectar() envuelto en try/catch que avisa 'mama-boton-missing' si falla.
    private const string ScriptBoton = """
        (function () {
          if (window.__mamaInstalado) {
            if (typeof window.__mamaInyectar === 'function') window.__mamaInyectar();
            return;
          }
          window.__mamaInstalado = true;
          var __mamaFaltaAvisada = false;
          var __mamaUltimaUrl = '';

          function esVideo() { return location.pathname.indexOf('/watch') === 0; }

          function esVisible(el) {
            if (!el || !el.isConnected) return false;
            var st = window.getComputedStyle(el);
            if (!st || st.display === 'none' || st.visibility === 'hidden' || st.visibility === 'collapse') return false;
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
            b.style.cssText = 'display:inline-flex;align-items:center;justify-content:center;gap:8px;height:36px;padding:0 16px;margin-left:8px;flex-shrink:0;border:0;border-radius:18px;background:#00a83c !important;color:#ffffff !important;font-family:Roboto,Arial,sans-serif;font-size:14px;font-weight:600;line-height:36px;cursor:pointer;white-space:nowrap;';
            var ns = 'http://www.w3.org/2000/svg';
            var svg = document.createElementNS(ns, 'svg');
            svg.setAttribute('viewBox', '0 0 24 24');
            svg.setAttribute('width', '20');
            svg.setAttribute('height', '20');
            svg.setAttribute('fill', 'none');
            svg.setAttribute('stroke', '#ffffff');
            svg.setAttribute('stroke-width', '2.2');
            svg.setAttribute('stroke-linecap', 'round');
            svg.setAttribute('stroke-linejoin', 'round');
            svg.style.flexShrink = '0';
            var p1 = document.createElementNS(ns, 'path');
            p1.setAttribute('d', 'M12 3v11m0 0l-4-4m4 4l4-4');
            var p2 = document.createElementNS(ns, 'path');
            p2.setAttribute('d', 'M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-2');
            svg.appendChild(p1);
            svg.appendChild(p2);
            var txt = document.createElement('span');
            txt.textContent = 'Descargar MP3';
            txt.style.color = '#ffffff';
            b.appendChild(svg);
            b.appendChild(txt);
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

          function avisarFalta(forzar) {
            if (!forzar && __mamaFaltaAvisada) return;
            __mamaFaltaAvisada = true;
            try { window.chrome.webview.postMessage('mama-boton-missing'); } catch (err) {}
          }

          function inyectar() {
            try {
              if (location.href !== __mamaUltimaUrl) {
                __mamaUltimaUrl = location.href;
                __mamaFaltaAvisada = false;
              }
              if (!esVideo()) return false;
              var existentes = document.querySelectorAll('#mama-descargar-mp3');
              if (existentes.length > 0) {
                var primero = existentes[0];
                for (var d = 1; d < existentes.length; d++) {
                  existentes[d].remove();
                }
                if (esVisible(primero)) { avisarOk(); return true; }
                primero.remove();
              }
              var cont = buscarContenedor();
              if (!cont) { avisarFalta(false); return false; }
              var boton = crearBoton();
              var like = cont.querySelector('segmented-like-dislike-button-view-model');
              if (esVisible(like)) {
                var despues = like;
                while (despues.parentElement && despues.parentElement !== cont) despues = despues.parentElement;
                if (despues.parentElement === cont) {
                  cont.insertBefore(boton, despues.nextSibling);
                } else {
                  cont.appendChild(boton);
                }
              } else {
                cont.appendChild(boton);
              }
              avisarOk();
              return true;
            } catch (err) {
              avisarFalta(true);
              return false;
            }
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
          window.__mamaInyectar = inyectar;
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

        // Franja inferior OCULTA por defecto (pedido de Rick): solo aparece
        // mientras se descarga, para mostrar el progreso, y al terminar.
        _barraInferior.Dock = DockStyle.Bottom;
        _barraInferior.Height = 100;
        _barraInferior.BackColor = Color.FromArgb(245, 245, 245);
        _barraInferior.Padding = new Padding(12, 8, 12, 8);
        _barraInferior.Visible = false;
        _barraInferior.Controls.Add(_lblEstado);
        _barraInferior.Controls.Add(_barra);

        // La píldora se añade DESPUÉS del WebView2 para quedar por delante
        // de él en el orden Z. Al mostrarla se vuelve a llamar a BringToFront.
        Controls.Add(_webView);
        Controls.Add(_pildoraRespaldo);
        _pildoraRespaldo.Location = new Point(
            ClientSize.Width - _pildoraRespaldo.Width - 14,
            ClientSize.Height - 14 - _pildoraRespaldo.Height);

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
            // Al navegar, C# reinicia la vigilancia (sin resetear si sigue siendo el mismo video)
            // y en NavigationCompleted invoca window.__mamaInyectar como refuerzo.
            web.SourceChanged += (_, _) => ReiniciarVigilanciaBoton();
            web.NavigationCompleted += async (_, e) =>
            {
                ReiniciarVigilanciaBoton();
                if (!e.IsSuccess)
                    return;
                try
                {
                    await web.ExecuteScriptAsync("if (window.__mamaInyectar) { window.__mamaInyectar(); }");
                }
                catch (Exception)
                {
                }
            };
            web.Navigate("https://www.youtube.com");
            _barraInferior.Visible = false;
        }
        catch (Exception)
        {
            MostrarEstado("YouTube no se pudo abrir. Revisa el internet y vuelve a abrir el programa. Si sigue igual, pídele ayuda a Rick.");
        }
    }

    private static string ObtenerClaveVideo(string url)
    {
        if (!EsPaginaDeVideo(url))
            return "";
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            if (uri.Host.Contains("youtu.be", StringComparison.OrdinalIgnoreCase))
            {
                var seg = uri.AbsolutePath.Trim('/').Split('/')[0];
                if (!string.IsNullOrEmpty(seg))
                    return "v:" + seg;
            }
            if (uri.AbsolutePath.StartsWith("/watch", StringComparison.OrdinalIgnoreCase))
            {
                var query = uri.Query.TrimStart('?');
                foreach (var parte in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = parte.Split('=', 2);
                    if (kv.Length == 2 && string.Equals(kv[0], "v", StringComparison.OrdinalIgnoreCase))
                    {
                        var val = Uri.UnescapeDataString(kv[1]);
                        if (!string.IsNullOrEmpty(val))
                            return "v:" + val;
                    }
                }
            }
        }
        return url.Split('#')[0];
    }

    /// <summary>
    /// Al cambiar de página: si sigue siendo el mismo video no reinicia el
    /// contador ni oculta la píldora; si es un video nuevo, reinicia y da 6 s.
    /// </summary>
    private void ReiniciarVigilanciaBoton()
    {
        var clave = ObtenerClaveVideo(_webView.Source?.ToString() ?? "");
        if (string.IsNullOrEmpty(clave))
        {
            _claveVideoActual = "";
            _botonOk = false;
            _segundosSinBoton = 0;
            _pildoraCerradaPorUsuario = false;
            _pildoraRespaldo.Visible = false;
            _temporizadorRespaldo.Stop();
            return;
        }
        if (string.Equals(clave, _claveVideoActual, StringComparison.Ordinal))
        {
            if (!_botonOk && !_pildoraCerradaPorUsuario && !_temporizadorRespaldo.Enabled)
                _temporizadorRespaldo.Start();
            return;
        }
        _claveVideoActual = clave;
        _botonOk = false;
        _segundosSinBoton = 0;
        _pildoraCerradaPorUsuario = false;
        _pildoraRespaldo.Visible = false;
        _temporizadorRespaldo.Start();
    }

    /// <summary>Cada segundo: si estamos en un video y el botón no apareció en 6 s, muestra la píldora y la mantiene al frente.</summary>
    private void RevisarBoton()
    {
        var clave = ObtenerClaveVideo(_webView.Source?.ToString() ?? "");
        if (string.IsNullOrEmpty(clave))
        {
            _claveVideoActual = "";
            _botonOk = false;
            _segundosSinBoton = 0;
            _pildoraCerradaPorUsuario = false;
            _temporizadorRespaldo.Stop();
            _pildoraRespaldo.Visible = false;
            return;
        }
        if (!string.Equals(clave, _claveVideoActual, StringComparison.Ordinal))
        {
            _claveVideoActual = clave;
            _botonOk = false;
            _segundosSinBoton = 0;
            _pildoraCerradaPorUsuario = false;
            _pildoraRespaldo.Visible = false;
        }
        if (_botonOk || _pildoraCerradaPorUsuario)
        {
            _temporizadorRespaldo.Stop();
            _pildoraRespaldo.Visible = false;
            return;
        }
        if (_pildoraRespaldo.Visible)
        {
            _pildoraRespaldo.BringToFront();
            return;
        }
        _segundosSinBoton++;
        if (_segundosSinBoton < 6)
            return;
        MostrarPildora();
        if (!_ocupado)
            MostrarEstado("El botón no apareció dentro de YouTube. Usa el botón verde flotante para descargar.");
    }

    private void MostrarPildora()
    {
        if (_pildoraCerradaPorUsuario)
            return;
        // El WebView2 es una ventana nativa: la píldora solo queda por
        // delante si se trae al frente al mostrarla.
        _pildoraRespaldo.Visible = true;
        _pildoraRespaldo.BringToFront();
    }

    private void AlRecibirMensaje(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var mensaje = e.TryGetWebMessageAsString();
        if (mensaje == "mama-boton-ok")
        {
            _botonOk = true;
            _pildoraRespaldo.Visible = false;
            _temporizadorRespaldo.Stop();
            return;
        }
        if (mensaje == "mama-boton-missing")
        {
            // El script no encontró dónde poner el botón (todavía): el
            // temporizador sigue contando y mostrará la píldora a los 6 s.
            _botonOk = false;
            if (!_pildoraCerradaPorUsuario && EsPaginaDeVideo(_webView.Source?.ToString() ?? "") && !_temporizadorRespaldo.Enabled)
                _temporizadorRespaldo.Start();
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
        // Pedido de Rick: nada abajo. Solo avisar con ventana si algo falla.
        if (texto.StartsWith("No se pudo") || texto.StartsWith("Falta") ||
            texto.StartsWith("Abre primero") || texto.StartsWith("YouTube no se pudo") ||
            texto.StartsWith("El botón no apareció"))
        {
            if (InvokeRequired)
            {
                BeginInvoke((Action)(() => MostrarEstado(texto)));
                return;
            }
            MessageBox.Show(texto, "YouTube con descarga MP3",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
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
