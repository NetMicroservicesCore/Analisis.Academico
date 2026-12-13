namespace Panorama.Domain.Seguridad;

/// <summary>Roles asignables por un administrador. La solicitud pública siempre usa Consulta.</summary>
public enum Rol
{
    /// <summary>Lectura académica.</summary>
    Consulta,
    /// <summary>Gestión de lotes de matrícula.</summary>
    Operador,
    /// <summary>Validación de procedencias.</summary>
    Revisor,
    /// <summary>Administración de cuentas y operaciones académicas.</summary>
    Administrador
}

/// <summary>Estado administrativo independiente del bloqueo transitorio.</summary>
public enum EstadoCuenta
{
    /// <summary>Requiere verificación y aprobación.</summary>
    Pendiente,
    /// <summary>Admite autenticación.</summary>
    Activa,
    /// <summary>Invalida sesiones y nuevos accesos.</summary>
    Suspendida
}

/// <summary>Proyección interna para decidir transiciones. El hash solo se incluye durante el login.</summary>
public sealed record CuentaUsuario(string Id, string Usuario, string Correo, EstadoCuenta Estado, Rol Rol,
    DateTime? Verificado, long Version, long Seguridad, int Fallos, DateTime? Hasta, string Hash = "")
{
    /// <summary>Evita incluir identificadores y credenciales en el texto diagnóstico.</summary>
    public override string ToString() => nameof(CuentaUsuario);

    /// <summary>Evalúa con hora UTC el bloqueo fijo. El límite exacto admite un nuevo intento.</summary>
    public bool Admite(DateTime ahora) => Estado == EstadoCuenta.Activa && Verificado.HasValue && !(Hasta > ahora);

    /// <summary>Devuelve la transición siguiente sin mutar la cuenta ni extender un bloqueo existente.</summary>
    public CuentaUsuario Intentar(bool correcta, DateTime ahora)
    {
        if (!Admite(ahora)) return this;
        int n = correcta ? 0 : (Hasta.HasValue ? 0 : Fallos) + 1;
        return this with { Fallos = n, Hasta = n == 5 ? ahora.AddMinutes(10) : null, Version = Version + 1 };
    }
}
