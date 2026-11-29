namespace LentSoft.Mobile.Services;

public class ApiUnavailableException : Exception
{
    public ApiUnavailableException() 
        : base("El servicio no está disponible en este momento. Por favor revisa tu conexión e intenta de nuevo.")
    {
    }

    public ApiUnavailableException(string message) 
        : base(message)
    {
    }

    public ApiUnavailableException(string message, Exception innerException) 
        : base(message, innerException)
    {
    }
}
