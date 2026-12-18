namespace Flora.App.Presentation;

/// <summary>
/// Сервис диалогов: модели представления не знают о Window и MessageBox,
/// поэтому в тестах подставляется фейк со счётчиками вызовов.
/// </summary>
public interface IDialogService
{
    void ShowFlowers();

    void ShowSuppliers();

    void ShowPackaging();

    void ShowClients();

    void ShowBatches();

    void ShowBouquets();

    void ShowBuilder();

    void ShowOrders();

    void ShowReports();

    void ShowSettings();

    /// <summary>Подтверждение действия (да/нет): UI-диалог, в тестах — фейк.</summary>
    bool Confirm(string message);
}
