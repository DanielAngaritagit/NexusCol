namespace NexusCol.Infrastructure.Services;

/// <summary>Configuración SMTP. El host/puerto/usuario van en appsettings.json; la contraseña vive solo en user-secrets/variables de entorno.</summary>
public class EmailSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromName { get; set; } = "NexusCol";
}
