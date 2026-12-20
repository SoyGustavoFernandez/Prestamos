using Prestamos.Application.Common;
using Prestamos.Application.Tablero;
using Prestamos.Domain.Prestamos;

namespace Prestamos.Application.Tests;

public class UtilidadesTests
{
    [Fact]
    public void Un_token_nuevo_lleva_prefijo_y_solo_se_guarda_su_hash()
    {
        var (token, prefijo, hash) = TokensApi.Generar();

        token.Should().StartWith("pst_");
        token.Should().StartWith(prefijo);
        hash.Should().Be(TokensApi.Hash(token)).And.NotContain(token);
        TokensApi.Hash(token + "x").Should().NotBe(hash);
        TokensApi.Generar().Token.Should().NotBe(token);
    }

    [Fact]
    public void La_huella_cambia_con_cualquier_dato_y_es_estable()
    {
        var a = Util.Huella(10m, "2026-12-20", MedioPago.Yape, "nota");

        a.Should().Be(Util.Huella(10m, "2026-12-20", MedioPago.Yape, "nota"));
        a.Should().NotBe(Util.Huella(10.01m, "2026-12-20", MedioPago.Yape, "nota"));
        a.Should().NotBe(Util.Huella(10m, "2026-12-21", MedioPago.Yape, "nota"));
        a.Should().NotBe(Util.Huella(10m, "2026-12-20", MedioPago.Plin, "nota"));
        a.Should().NotBe(Util.Huella(10m, "2026-12-20", MedioPago.Yape, null));
    }

    [Fact]
    public void Los_errores_de_concurrencia_e_idempotencia_tienen_codigo_estable()
    {
        Util.Concurrencia().Codigo.Should().Be("concurrencia");
        Util.Concurrencia().Tipo.Should().Be(TipoError.Conflicto);
        Util.IdempotenciaConflicto().Codigo.Should().Be("idempotencia_conflicto");
    }

    [Fact]
    public void La_version_es_el_rowversion_en_base64()
    {
        Util.Version([0, 0, 0, 0, 0, 0, 0x07, 0xD1]).Should().Be("AAAAAAAAB9E=");
    }
}
