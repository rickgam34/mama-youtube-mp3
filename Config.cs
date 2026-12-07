namespace MamaYoutubeMp3;

/// <summary>
/// Todo lo que cambia entre versiones o de repo, en UN SOLO lugar.
/// Para cambiar de cuenta o de repo, se toca solo aquí.
/// </summary>
public static class Config
{
    /// <summary>Dueño del repo de GitHub donde viven las actualizaciones.</summary>
    public const string DuenoGitHub = "rickgam34";

    /// <summary>Nombre del repo de GitHub.</summary>
    public const string RepoGitHub = "mama-youtube-mp3";

    /// <summary>Versión de ESTA copia del programa. Se sube en cada release (1.0.0, 1.1.0, ...).</summary>
    public const string VersionActual = "1.0.3";

    /// <summary>Nombre del zip de actualización que se publica como asset en cada release de GitHub.</summary>
    public const string NombreAssetActualizacion = "MamaYouTubeMP3-actualizacion.zip";

    /// <summary>Nombre del exe del programa.</summary>
    public const string NombreExe = "MamaYoutubeMp3.exe";

    /// <summary>
    /// Archivo local opcional que guarda la última versión aplicada por el actualizador.
    /// Permite publicar zips parciales (p. ej. solo yt-dlp.exe) sin tener que reenviar
    /// MamaYoutubeMp3.exe únicamente para subir VersionActual.
    /// </summary>
    public const string ArchivoVersionInstalada = "version-instalada.txt";
}
