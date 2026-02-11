

namespace JobApplicationManager.Services
{
    public class ToastService
    {
        public event Action<ToastMessage>? OnShow;

        public void ShowSuccess(string message)
        {
            OnShow?.Invoke(new ToastMessage("Success", message, ToastVariant.Success));
        }

        public void ShowError(string message)
        {
            OnShow?.Invoke(new ToastMessage("Error", message, ToastVariant.Error));
        }

        public void ShowInfo(string message)
        {
            OnShow?.Invoke(new ToastMessage("Info", message, ToastVariant.Info));
        }
    }

    public enum ToastVariant
    {
        Success,
        Error,
        Info
    }

    public record ToastMessage(string Title, string Message, ToastVariant Variant);
}
