namespace Nexum.Services;

/// <summary>
/// Registro mínimo en fichero. La aplicación no puede depender de infraestructura externa, así que
/// escribe líneas de texto con marca de tiempo en el directorio de datos del usuario. Un fallo al
/// registrar nunca debe interrumpir la ejecución.
/// </summary>
public sealed class LogService
{
    /// <summary>Días que se conservan los ficheros de registro antes de borrarlos.</summary>
    private const int RetentionDays = 7;

    private readonly PathService _paths;
    private readonly object _sync = new();
    private bool _cleanupDone;

    public LogService(PathService paths)
    {
        _paths = paths;
    }

    public void Info(string message) => Write("INFO", message, null);

    public void Warn(string message) => Write("WARN", message, null);

    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        try
        {
            CleanOldLogs();

            string file = Path.Combine(
                _paths.LogsDirectory,
                $"app-{DateTime.Now:yyyyMMdd}{_paths.FileExtensionForLogs}");

            lock (_sync)
            {
                using var writer = new StreamWriter(file, append: true);
                writer.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}");
                if (exception is not null)
                {
                    writer.WriteLine(exception);
                }
            }
        }
        catch (Exception)
        {
            // Registrar es best-effort.
        }
    }

    /// <summary>
    /// Borra los registros más antiguos que la retención. Se hace una sola vez por sesión, al primer
    /// registro, para que el directorio no crezca sin límite con el uso diario.
    /// </summary>
    private void CleanOldLogs()
    {
        if (_cleanupDone)
        {
            return;
        }

        _cleanupDone = true;

        try
        {
            foreach (string file in Directory.EnumerateFiles(_paths.LogsDirectory, "*" + _paths.FileExtensionForLogs))
            {
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-RetentionDays))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception)
        {
            // La limpieza es oportunista y nunca debe interrumpir.
        }
    }
}
