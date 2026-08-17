using NexusCol.Application.Validation;
using NexusCol.Domain.Enums;
using Xunit;

namespace NexusCol.Tests;

public class ColombianIdValidatorTests
{
    [Theory]
    [InlineData("1234567")]
    [InlineData("1234567890")]
    public void CC_numeros_validos_de_6_a_10_digitos_pasan(string numero)
    {
        Assert.True(ColombianIdValidator.EsValido(TipoDocumento.CC, numero));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678901")]
    [InlineData("12A4567")]
    [InlineData("")]
    public void CC_numeros_invalidos_no_pasan(string numero)
    {
        Assert.False(ColombianIdValidator.EsValido(TipoDocumento.CC, numero));
    }

    [Theory]
    [InlineData("900123456", 8)]
    [InlineData("860502609", 1)]
    [InlineData("800197268", 4)]
    public void CalcularDigitoVerificacion_devuelve_el_digito_oficial_DIAN(string nitBase, int dvEsperado)
    {
        Assert.Equal(dvEsperado, ColombianIdValidator.CalcularDigitoVerificacion(nitBase));
    }

    [Fact]
    public void NIT_con_digito_de_verificacion_correcto_es_valido()
    {
        Assert.True(ColombianIdValidator.EsValido(TipoDocumento.NIT, "900123456-8"));
    }

    [Fact]
    public void NIT_con_digito_de_verificacion_incorrecto_es_invalido()
    {
        Assert.False(ColombianIdValidator.EsValido(TipoDocumento.NIT, "900123456-7"));
    }

    [Fact]
    public void NIT_sin_digito_de_verificacion_solo_valida_formato()
    {
        Assert.True(ColombianIdValidator.EsValido(TipoDocumento.NIT, "900123456"));
    }

    [Fact]
    public void NIT_con_base_de_longitud_invalida_es_invalido()
    {
        Assert.False(ColombianIdValidator.EsValido(TipoDocumento.NIT, "123-4"));
    }
}
