using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api.Dtos;
using Agrosoft.Infrastructure.Api;

namespace Agrosoft.Infrastructure.Tests.Api;

public class UsuarioMapperTests
{
    [Fact]
    public void TryMapear_ConservaLaFotoDelLogin()
    {
        var dto = new UsuarioDto("7", "Carlos", "Mendoza", "admin@agrosoft.co", "1", "3", "ADMINISTRADOR", "activo", "data:image/png;base64,AAAA");

        Assert.True(UsuarioMapper.TryMapear(dto, out var usuario));
        Assert.Equal("data:image/png;base64,AAAA", usuario.Foto);
        Assert.True(UsuarioMapper.TryMapear(dto with { FotoPerfil = null }, out var sinFoto));
        Assert.Null(sinFoto.Foto);
    }

    [Theory]
    [InlineData("ADMINISTRADOR", Rol.Administrador)]
    [InlineData("ENCARGADO_TECNICO", Rol.Tecnico)]
    [InlineData("APRENDIZ", Rol.Aprendiz)]
    [InlineData("admin", Rol.Administrador)]
    [InlineData("productor", Rol.Tecnico)]
    [InlineData(" aprendiz ", Rol.Aprendiz)]
    public void TryMapearRol_AceptaValoresDelBackendYDelPrototipo(string valor, Rol esperado)
    {
        Assert.True(UsuarioMapper.TryMapearRol(valor, out var rol));
        Assert.Equal(esperado, rol);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SUPERUSUARIO")]
    public void TryMapearRol_RechazaValoresDesconocidos(string? valor) =>
        Assert.False(UsuarioMapper.TryMapearRol(valor, out _));

    [Theory]
    [InlineData(null, EstadoUsuario.Activo)]
    [InlineData("activo", EstadoUsuario.Activo)]
    [InlineData("ACTIVO", EstadoUsuario.Activo)]
    [InlineData("inactivo", EstadoUsuario.Inactivo)]
    [InlineData("pendiente", EstadoUsuario.Inactivo)]
    [InlineData("otro", EstadoUsuario.Inactivo)]
    public void MapearEstado_SoloActivoConcedeAcceso(string? valor, EstadoUsuario esperado) =>
        Assert.Equal(esperado, UsuarioMapper.MapearEstado(valor));

    [Fact]
    public void TryMapear_NormalizaCorreoYCompletaCamposOpcionales()
    {
        var dto = new UsuarioDto("7", " Laura ", null, " Laura@Agrosoft.CO ", null, null, "ENCARGADO_TECNICO", "activo");

        Assert.True(UsuarioMapper.TryMapear(dto, out var usuario));
        Assert.Equal("laura@agrosoft.co", usuario.Correo);
        Assert.Equal("Laura", usuario.Nombre);
        Assert.Equal(string.Empty, usuario.Apellido);
        Assert.Equal(string.Empty, usuario.Telefono);
    }

    [Theory]
    [InlineData(null, "a@b.co")]
    [InlineData("7", null)]
    [InlineData("7", " ")]
    public void TryMapear_SinIdentidad_Falla(string? id, string? correo) =>
        Assert.False(UsuarioMapper.TryMapear(new UsuarioDto(id, null, null, correo, null, null, "APRENDIZ", null), out _));
}
