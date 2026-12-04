using Agrosoft.Core.Users;

namespace Agrosoft.Core.Security;

/// <summary>Autorización por rol, módulo y acción.</summary>
public interface IPermissionService
{
    bool Puede(Rol rol, ModuloSistema modulo, AccionPermiso accion);

    bool PuedeVer(Rol rol, ModuloSistema modulo);
}
