namespace NexusCol.Domain.Common;

/// <summary>Roles fijos del sistema (ASP.NET Core Identity). Un usuario Admin/Operador pertenece a un único Tenant.</summary>
public static class AppRoles
{
    public const string SuperAdmin = "SuperAdmin"; // dueño de la plataforma NexusCol, gestiona tenants
    public const string Admin = "Admin";           // dueño/administrador del negocio (tenant)
    public const string Operador = "Operador";     // staff que atiende reservas
    public const string Cliente = "Cliente";       // usuario final que reserva

    public static readonly string[] Todos = [SuperAdmin, Admin, Operador, Cliente];
}
