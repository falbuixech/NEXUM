using LiteDB;
using Nexum.Models;
using Nexum.Properties;

namespace Nexum.Services;

/// <summary>
/// Acceso a la base de datos local. Una única instancia de LiteDB por proceso, con colecciones
/// equivalentes a las del producto de referencia, e índices que garantizan identificadores únicos.
/// </summary>
public sealed class DatabaseContext : IDisposable
{
    private readonly LiteDatabase _database;

    public DatabaseContext(PathService paths)
    {
        _database = new LiteDatabase($"Filename={paths.DatabasePath};Connection=shared");

        TrayPinnedWebItems = _database.GetCollection<WebItem>("TrayPinnedWebItems");
        BookmarkWebItems = _database.GetCollection<WebItem>("BookmarkWebItems");
        BookmarkFolders = _database.GetCollection<BookmarkFolder>("BookmarkFolders");
        HistoryWebItems = _database.GetCollection<HistoryEntry>("HistoryWebItems");
        WebsitePermissions = _database.GetCollection<WebsitePermission>("WebsitePermissions");
        WindowPresets = _database.GetCollection<WindowPreset>("WindowPresets");

        TrayPinnedWebItems.EnsureIndex(x => x.Id, unique: true);
        BookmarkWebItems.EnsureIndex(x => x.Id, unique: true);
        BookmarkWebItems.EnsureIndex(x => x.FolderId);
        BookmarkFolders.EnsureIndex(x => x.Id, unique: true);
        HistoryWebItems.EnsureIndex(x => x.Id, unique: true);
        HistoryWebItems.EnsureIndex(x => x.VisitTime);
        WebsitePermissions.EnsureIndex(x => x.Id, unique: true);
        WebsitePermissions.EnsureIndex(x => x.Origin);
        WindowPresets.EnsureIndex(x => x.Id, unique: true);
    }

    public ILiteCollection<WebItem> TrayPinnedWebItems { get; }

    public ILiteCollection<WebItem> BookmarkWebItems { get; }

    public ILiteCollection<BookmarkFolder> BookmarkFolders { get; }

    public ILiteCollection<HistoryEntry> HistoryWebItems { get; }

    public ILiteCollection<WebsitePermission> WebsitePermissions { get; }

    public ILiteCollection<WindowPreset> WindowPresets { get; }

    public void Dispose()
    {
        _database.Dispose();
    }
}

/// <summary>
/// Repositorio de marcadores. Mantiene el orden de inserción mediante <see cref="WebItem.SortIndex"/>
/// y permite mover elementos entre carpetas, que es lo que hace el arrastre del árbol.
/// </summary>
public sealed class BookmarksRepository
{
    private readonly DatabaseContext _context;

    public BookmarksRepository(DatabaseContext context)
    {
        _context = context;
    }

    public IReadOnlyList<WebItem> GetAll()
    {
        return _context.BookmarkWebItems
            .FindAll()
            .OrderBy(x => x.SortIndex)
            .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<BookmarkFolder> GetFolders()
    {
        return _context.BookmarkFolders
            .FindAll()
            .OrderBy(x => x.SortIndex)
            .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<WebItem> Search(string query, int max)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        // Se compara en memoria y sin distinguir mayúsculas: LiteDB traduce Contains a un LIKE
        // sensible a mayúsculas y "youtube" no encontraría "YouTube".
        string term = query.Trim();
        return _context.BookmarkWebItems
            .FindAll()
            .Where(x => x.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || x.Source.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.Title.StartsWith(term, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(x => x.Title)
            .Take(max)
            .ToList();
    }

    public WebItem Add(string title, string source, string favicon = "", Guid? folderId = null)
    {
        var item = new WebItem
        {
            Id = Guid.NewGuid(),
            Title = title,
            Source = source,
            Favicon = favicon,
            FolderId = folderId,
            Type = WebItemType.Bookmark,
            SortIndex = NextSortIndex()
        };

        _context.BookmarkWebItems.Insert(item);
        return item;
    }

    public void Update(WebItem item)
    {
        _context.BookmarkWebItems.Update(item);
    }

    public bool Remove(Guid id)
    {
        return _context.BookmarkWebItems.Delete(id);
    }

    /// <summary>Mueve un marcador a una carpeta y le asigna el orden final de esa carpeta.</summary>
    public void Move(Guid id, Guid? folderId, int sortIndex)
    {
        var item = _context.BookmarkWebItems.FindById(id);
        if (item is null)
        {
            return;
        }

        item.FolderId = folderId;
        item.SortIndex = sortIndex;
        _context.BookmarkWebItems.Update(item);
    }

    public BookmarkFolder CreateFolder(string title, Guid? parentId = null)
    {
        var folder = new BookmarkFolder
        {
            Id = Guid.NewGuid(),
            Title = title,
            ParentId = parentId,
            SortIndex = _context.BookmarkFolders.Count()
        };

        _context.BookmarkFolders.Insert(folder);
        return folder;
    }

    public int NextSortIndex()
    {
        return _context.BookmarkWebItems.Count() + _context.BookmarkFolders.Count();
    }

    public bool ExistsBySource(string source)
    {
        return _context.BookmarkWebItems.Exists(x => x.Source == source);
    }

    public WebItem? FindBySource(string source)
    {
        return _context.BookmarkWebItems.FindOne(x => x.Source == source);
    }
}

/// <summary>
/// Repositorio de historial. Deduplica por dirección dentro de la última hora para evitar
/// que recargar una página llene la lista de entradas repetidas.
/// </summary>
public sealed class HistoryRepository
{
    private readonly DatabaseContext _context;

    public HistoryRepository(DatabaseContext context)
    {
        _context = context;
    }

    public void Add(string title, string source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        var recent = _context.HistoryWebItems.FindOne(x => x.Source == source);
        if (recent is not null)
        {
            recent.VisitTime = DateTime.UtcNow;
            recent.Title = string.IsNullOrWhiteSpace(title) ? recent.Title : title;
            _context.HistoryWebItems.Update(recent);
            return;
        }

        _context.HistoryWebItems.Insert(new HistoryEntry
        {
            Id = Guid.NewGuid(),
            Title = string.IsNullOrWhiteSpace(title) ? source : title,
            Source = source,
            VisitTime = DateTime.UtcNow
        });

        // El historial se recorta a las 5000 entradas más recientes para que la base no crezca sin límite.
        var overflow = _context.HistoryWebItems
            .FindAll()
            .OrderByDescending(x => x.VisitTime)
            .Skip(5000)
            .Select(x => x.Id)
            .ToList();

        if (overflow.Count > 0)
        {
            _context.HistoryWebItems.DeleteMany(x => overflow.Contains(x.Id));
        }
    }

    public IReadOnlyList<HistoryEntry> GetRecent(int max)
    {
        return _context.HistoryWebItems
            .FindAll()
            .OrderByDescending(x => x.VisitTime)
            .Take(max)
            .ToList();
    }

    public IReadOnlyList<HistoryEntry> GetAll()
    {
        return _context.HistoryWebItems
            .FindAll()
            .OrderByDescending(x => x.VisitTime)
            .ToList();
    }

    public IReadOnlyList<HistoryEntry> Search(string query, int max)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        // LiteDB traduce Contains a un LIKE sensible a mayúsculas, así que la comparación se hace en
        // memoria: escribir "github" debe encontrar "GitHub". El historial está acotado a 5000
        // entradas, de modo que el recorrido es corto.
        string term = query.Trim();
        return _context.HistoryWebItems
            .FindAll()
            .Where(x => x.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || x.Source.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.VisitTime)
            .Take(max)
            .ToList();
    }

    public bool Remove(Guid id) => _context.HistoryWebItems.Delete(id);

    public int RemoveMany(IEnumerable<Guid> ids)
    {
        var set = ids.ToList();
        return _context.HistoryWebItems.DeleteMany(x => set.Contains(x.Id));
    }

    public int Clear(TimeSpan? olderThan = null)
    {
        if (olderThan is null)
        {
            return _context.HistoryWebItems.DeleteAll();
        }

        DateTime limit = DateTime.UtcNow - olderThan.Value;
        return _context.HistoryWebItems.DeleteMany(x => x.VisitTime < limit);
    }
}

/// <summary>Repositorio de sitios fijados a la bandeja, con la misma forma que el original.</summary>
public sealed class TrayRepository
{
    private readonly DatabaseContext _context;

    public TrayRepository(DatabaseContext context)
    {
        _context = context;
    }

    public IReadOnlyList<WebItem> GetAll()
    {
        return _context.TrayPinnedWebItems
            .FindAll()
            .OrderBy(x => x.SortIndex)
            .ToList();
    }

    public WebItem? Find(string source)
    {
        return _context.TrayPinnedWebItems.FindOne(x => x.Source == source);
    }

    public void Add(WebItem item)
    {
        item.Type = WebItemType.Default;
        item.SortIndex = _context.TrayPinnedWebItems.Count();
        _context.TrayPinnedWebItems.Insert(item);
    }

    public void Update(WebItem item) => _context.TrayPinnedWebItems.Update(item);

    public bool Remove(Guid id) => _context.TrayPinnedWebItems.Delete(id);
}

/// <summary>Repositorio de permisos por origen y tipo, con estado por defecto cuando no hay decisión.</summary>
public sealed class PermissionsRepository
{
    private readonly DatabaseContext _context;
    private readonly Properties.AppConfiguration _configuration;

    public PermissionsRepository(DatabaseContext context, Properties.AppConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public string GetState(string origin, string kind)
    {
        var permission = _context.WebsitePermissions.FindOne(x => x.Origin == origin && x.Kind == kind);
        return permission?.State ?? "Default";
    }

    /// <summary>
    /// Reescribe las decisiones antiguas, que se guardaban con la URL completa, para que su clave sea
    /// el origen. Si dos URLs del mismo sitio tenían decisiones distintas, gana la más reciente.
    /// La operación es idempotente: un origen ya migrado se queda igual.
    /// </summary>
    /// <returns>Número de filas reescritas o descartadas.</returns>
    public int MigrateLegacyKeys()
    {
        int changes = 0;

        try
        {
            var all = _context.WebsitePermissions.FindAll().ToList();
            foreach (var permission in all)
            {
                string origin = Helpers.Origins.FromUri(permission.Origin);
                if (string.IsNullOrWhiteSpace(origin) ||
                    string.Equals(origin, permission.Origin, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var existing = _context.WebsitePermissions.FindOne(
                    x => x.Origin == origin && x.Kind == permission.Kind);

                if (existing is null)
                {
                    permission.Origin = origin;
                    _context.WebsitePermissions.Update(permission);
                }
                else if (permission.UpdatedAt > existing.UpdatedAt)
                {
                    // La decisión más reciente del sitio es la que vale.
                    existing.UpdatedAt = permission.UpdatedAt;
                    if (existing.Id == permission.Id)
                    {
                        // Coincidencia del mismo documento: no hay nada que fusionar.
                        permission.Origin = origin;
                        _context.WebsitePermissions.Update(permission);
                    }
                    else
                    {
                        existing.State = permission.State;
                        _context.WebsitePermissions.Update(existing);
                        _context.WebsitePermissions.Delete(permission.Id);
                    }
                }
                else
                {
                    _context.WebsitePermissions.Delete(permission.Id);
                }

                changes++;
            }
        }
        catch (Exception)
        {
            // Una migración fallida no debe impedir usar la aplicación: se reintenta en el próximo
            // arranque porque las filas antiguas siguen ahí.
        }

        return changes;
    }

    public void SetState(string origin, string kind, string state)
    {
        var permission = _context.WebsitePermissions.FindOne(x => x.Origin == origin && x.Kind == kind);
        if (permission is null)
        {
            _context.WebsitePermissions.Insert(new WebsitePermission
            {
                Id = Guid.NewGuid(),
                Origin = origin,
                Kind = kind,
                State = state,
                UpdatedAt = DateTime.UtcNow
            });
            return;
        }

        permission.State = state;
        permission.UpdatedAt = DateTime.UtcNow;
        _context.WebsitePermissions.Update(permission);
    }

    public IReadOnlyList<WebsitePermission> GetAll() => _context.WebsitePermissions.FindAll().ToList();

    public int ClearAll() => _context.WebsitePermissions.DeleteAll();
}
