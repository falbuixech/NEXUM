namespace Nexum.ViewModels;

/// <summary>
/// Contrato que la ventana ofrece a su modelo de vista. Mantiene el modelo libre de tipos de
/// WinUI y permite probar la lógica de navegación con un doble de prueba.
/// </summary>
public interface IBrowserHost
{
    void Navigate(string address);

    void GoBack();

    void GoForward();

    void Reload();

    void ShowHome();

    void ShowBookmarks();

    void ShowHistory();

    void ShowFind();

    void ToggleFullScreen();

    void ToggleDevTools();

    void CloseWindow();

    void HideWindow();

    void SetToolbarExpanded(bool expanded);
}
