namespace NexusCol.Domain.Enums;

public enum EstadoPago
{
    Pendiente = 1,
    Aprobado = 2,
    Rechazado = 3,
    Reembolsado = 4
}

/// <summary>Pasarela de pago simulada (Colombia 2026).</summary>
public enum PasarelaPago
{
    Epayco = 1,
    Wompi = 2
}
