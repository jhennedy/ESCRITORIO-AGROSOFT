using Agrosoft.Core.Security;
using Agrosoft.Core.Users;

namespace Agrosoft.Core.Tests.Security;

public class PermissionServiceTests
{
    private readonly PermissionService _servicio = new();

    [Theory]
    [InlineData(ModuloSistema.Usuarios)]
    [InlineData(ModuloSistema.Finanzas)]
    [InlineData(ModuloSistema.Reportes)]
    [InlineData(ModuloSistema.Sensores)]
    public void Administrador_PuedeVerSusModulos(ModuloSistema modulo) =>
        Assert.True(_servicio.PuedeVer(Rol.Administrador, modulo));

    [Fact]
    public void Administrador_SoloApruebaEnActividadesYFitosanitario()
    {
        Assert.True(_servicio.Puede(Rol.Administrador, ModuloSistema.Actividades, AccionPermiso.Aprobar));
        Assert.True(_servicio.Puede(Rol.Administrador, ModuloSistema.Fitosanitario, AccionPermiso.Aprobar));
        Assert.False(_servicio.Puede(Rol.Administrador, ModuloSistema.Inventario, AccionPermiso.Aprobar));
    }

    [Fact]
    public void Administrador_PuedeEliminar() =>
        Assert.True(_servicio.Puede(Rol.Administrador, ModuloSistema.Usuarios, AccionPermiso.Eliminar));

    [Theory]
    [InlineData(Rol.Administrador)]
    [InlineData(Rol.Tecnico)]
    [InlineData(Rol.Aprendiz)]
    public void NingunRol_PuedeVerRoles_ComoEnElPrototipo(Rol rol) =>
        Assert.False(_servicio.PuedeVer(rol, ModuloSistema.Roles));

    [Fact]
    public void Tecnico_NoVeUsuariosNiFinanzas()
    {
        Assert.False(_servicio.PuedeVer(Rol.Tecnico, ModuloSistema.Usuarios));
        Assert.False(_servicio.PuedeVer(Rol.Tecnico, ModuloSistema.Finanzas));
    }

    [Fact]
    public void Tecnico_CreaYEditaSoloEnModulosDeEscritura()
    {
        Assert.True(_servicio.Puede(Rol.Tecnico, ModuloSistema.Inventario, AccionPermiso.Crear));
        Assert.True(_servicio.Puede(Rol.Tecnico, ModuloSistema.Actividades, AccionPermiso.Editar));
        Assert.True(_servicio.PuedeVer(Rol.Tecnico, ModuloSistema.Sensores));
        Assert.False(_servicio.Puede(Rol.Tecnico, ModuloSistema.Sensores, AccionPermiso.Crear));
    }

    [Theory]
    [InlineData(AccionPermiso.Eliminar)]
    [InlineData(AccionPermiso.Aprobar)]
    public void Tecnico_NuncaEliminaNiAprueba(AccionPermiso accion) =>
        Assert.False(_servicio.Puede(Rol.Tecnico, ModuloSistema.Actividades, accion));

    [Fact]
    public void Aprendiz_EsSoloLectura()
    {
        Assert.True(_servicio.PuedeVer(Rol.Aprendiz, ModuloSistema.Actividades));
        Assert.False(_servicio.Puede(Rol.Aprendiz, ModuloSistema.Actividades, AccionPermiso.Crear));
        Assert.False(_servicio.Puede(Rol.Aprendiz, ModuloSistema.Actividades, AccionPermiso.Editar));
    }

    [Theory]
    [InlineData(ModuloSistema.Ventas)]
    [InlineData(ModuloSistema.Reportes)]
    [InlineData(ModuloSistema.Usuarios)]
    [InlineData(ModuloSistema.Finanzas)]
    public void Aprendiz_NoVeModulosRestringidos(ModuloSistema modulo) =>
        Assert.False(_servicio.PuedeVer(Rol.Aprendiz, modulo));

    [Fact]
    public void RolDesconocido_NoTienePermisos() =>
        Assert.False(_servicio.PuedeVer((Rol)99, ModuloSistema.Wiki));
}
