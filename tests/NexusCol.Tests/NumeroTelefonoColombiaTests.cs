using NexusCol.Domain.Common;
using Xunit;

namespace NexusCol.Tests;

public class NumeroTelefonoColombiaTests
{
    [Theory]
    [InlineData("3001234567", "+573001234567")]
    [InlineData("300 123 4567", "+573001234567")]
    [InlineData("+57 300 123 4567", "+573001234567")]
    [InlineData("+13051234567", "+13051234567")]
    public void AE164_normaliza_formatos_comunes(string entrada, string esperado)
    {
        Assert.Equal(esperado, NumeroTelefonoColombia.AE164(entrada));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AE164_valores_vacios_devuelve_null(string? entrada)
    {
        Assert.Null(NumeroTelefonoColombia.AE164(entrada));
    }
}
