using Agrosoft.Core.Auth;

namespace Agrosoft.Core.Tests.Auth;

public class LoginValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CorreoVacio_DevuelveMensajeDeCorreoRequerido(string? correo) =>
        Assert.Equal(LoginValidator.MensajeCorreoRequerido, LoginValidator.Validar(correo, "clave"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ContrasenaVacia_DevuelveMensajeDeContrasenaRequerida(string? contrasena) =>
        Assert.Equal(LoginValidator.MensajeContrasenaRequerida, LoginValidator.Validar("a@b.co", contrasena));

    [Fact]
    public void CorreoYContrasenaVacios_PrimeroSeReportaElCorreo() =>
        Assert.Equal(LoginValidator.MensajeCorreoRequerido, LoginValidator.Validar("", ""));

    [Theory]
    [InlineData("sinarroba.co")]
    [InlineData("a@b")]
    [InlineData("a b@c.co")]
    [InlineData("@dominio.co")]
    public void CorreoMalFormado_DevuelveMensajeDeFormato(string correo) =>
        Assert.Equal(LoginValidator.MensajeCorreoInvalido, LoginValidator.Validar(correo, "clave"));

    [Theory]
    [InlineData("admin@agrosoft.co")]
    [InlineData("  admin@agrosoft.co  ")]
    [InlineData("nombre.apellido@sena.edu.co")]
    public void DatosValidos_NoDevuelveError(string correo) =>
        Assert.Null(LoginValidator.Validar(correo, "clave"));

    [Fact]
    public void NormalizarCorreo_QuitaEspaciosYPasaAMinusculas() =>
        Assert.Equal("admin@agrosoft.co", LoginValidator.NormalizarCorreo("  Admin@AgroSoft.CO "));
}
