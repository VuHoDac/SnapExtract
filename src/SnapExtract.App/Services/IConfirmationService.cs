namespace SnapExtract.App.Services;

// Keeps modal message boxes out of the view model.
public interface IConfirmationService
{
    /// <summary>Asks a yes/no question; returns true only when the user explicitly agrees.</summary>
    bool Confirm(string title, string message);
}
