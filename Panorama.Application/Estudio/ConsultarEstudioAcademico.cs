using Panorama.Application.Bachilleratos;
using Panorama.Domain.Estudio;

namespace Panorama.Application.Estudio;

/// <summary>Orquesta el estudio sobre una sola lectura y conserva las mismas poblaciones para los modelos anidados.</summary>
public sealed class ConsultarEstudioAcademico(IConsultaBachilleratos periodos, IFuenteEstudio fuente,
    IMotorLogistico motor, OpcionesEstudio opciones)
{
    /// <summary>Selecciona el último periodo si se omite. Rechaza periodos ajenos y propaga cancelación y fallos de Atlas.</summary>
    public async Task<ResultadoEstudio> EjecutarAsync(string? periodo, CancellationToken ct)
    {
        var disponibles = await periodos.PeriodosAsync(ct);
        periodo ??= disponibles.FirstOrDefault();
        if (periodo == null) return new(null, disponibles, "Sin periodo", null);
        if (!disponibles.Contains(periodo)) throw new PeriodoEstudioInvalidoException();
        var criterio = opciones.Cohortes.GetValueOrDefault(periodo);
        var cohorte = await fuente.LeerCohorteAsync(periodo, criterio == "PrimerCuatrimestre", ct);
        string titulo = criterio switch
        {
            "PrimerCuatrimestre" => "Primer cuatrimestre, aproximación a nuevo ingreso",
            "Certificada" => "Corte certificado de nuevo ingreso",
            _ => "Cohorte de nuevo ingreso pendiente de validación. Análisis preliminar de todo el periodo."
        };
        return new(periodo, disponibles, titulo, Analizar(cohorte, ct));
    }

    /// <summary>Construye P, F, I y M, fusiona niveles una sola vez y produce únicamente agregados para MVC.</summary>
    public Informe Analizar(Cohorte cohorte, CancellationToken ct)
    {
        var p = cohorte.Datos;
        var f = p.Where(x => x.Estructura.HasValue).ToArray();
        var i = p.Where(x => x.Ingreso != null).ToArray();
        var m = f.Where(x => x.Ingreso != null).ToArray();
        var niveles = Familia.Fusionar(Enumerable.Range(0, 4).Select(j => m.Count(x => x.Ingreso!.Nivel == j)).ToArray());
        var resumen = new CohorteResumen(p.Length, f.Length, i.Length, m.Length, cohorte.Flujo, cohorte.Incidencias, niveles,
            Familia.Rangos.Select(r => i.Count(x => x.Ingreso == r)).ToArray());
        var familias = Familia.Estructuras.Select((etiqueta, j) =>
            Resumir(etiqueta, f.Where(x => x.Estructura == j).ToArray())).ToArray();
        var ingresos = niveles.Bloques.Select((b, j) =>
            Resumir(b.Nombre, i.Where(x => niveles.Indice(x.Ingreso!) == j).ToArray())).ToArray();
        var porIngreso = niveles.Bloques.Select((b, j) =>
            Cruzar(b.Nombre, m.Where(x => niveles.Indice(x.Ingreso!) == j).ToArray())).ToArray();
        var carreras = CarrerasManager.Permitidas.Select((c, j) => Cruzar(c, f.Where(x => x.Carrera == j).ToArray())).ToArray();
        var orden = Enumerable.Range(0, 2).Select(j => m.Where(x => x.Estructura == j)
            .Average(x => (double?)x.Ingreso!.Orden)).ToArray();
        var bajo = Evaluar(f, m, niveles, 7.5m, true, ct);
        return new(resumen, familias, ingresos, porIngreso, carreras, bajo, Evaluar(f, m, niveles, null, true, ct),
            [Evaluar(f, m, niveles, 7, false, ct), bajo, Evaluar(f, m, niveles, 8, false, ct)], orden);
    }

    /// <summary>Media individual y tasas de bajo y alto con Wilson al 95 %. La base vacía devuelve valores nulos.</summary>
    private static Resumen Resumir(string nombre, Observacion[] datos) => new(nombre, datos.Length,
        datos.Average(x => (decimal?)x.Nota), Estadistica.Wilson(datos.Count(x => x.Evento(7.5m)), datos.Length),
        Estadistica.Wilson(datos.Count(x => x.Evento(null)), datos.Length));

    /// <summary>Proporción de evento en una estructura familiar concreta. El corte nulo representa promedio alto.</summary>
    private static Tasa Proporcion(Observacion[] muestra, int estructura, decimal? corte) =>
        Estadistica.Wilson(muestra.Count(x => x.Estructura == estructura && x.Evento(corte)),
            muestra.Count(x => x.Estructura == estructura));

    /// <summary>Series del gráfico de promedios bajos por estructura a partir del subconjunto indicado.</summary>
    private static Cruce Cruzar(string grupo, Observacion[] datos) =>
        new(grupo, Proporcion(datos, 0, 7.5m), Proporcion(datos, 1, 7.5m));

    /// <summary>Construye celdas binomiales con referencias Ambos, Hombre, Ingeniería y primer nivel.
    /// El orden de columnas es intercepto, estructura, sexo, tres carreras, niveles e interacciones.</summary>
    private static Celda[] ConstruirMatriz(Observacion[] m, Particion niveles, decimal? corte, bool ingreso, bool interaccion)
    {
        var grupos = m.GroupBy(x => (Estructura: x.Estructura!.Value, x.Mujer, x.Carrera, Nivel: niveles.Indice(x.Ingreso!)));
        List<Celda> celdas = [];
        foreach (var grupo in grupos)
        {
            var g = grupo.Key;
            List<double> fila = [1, g.Estructura, g.Mujer ? 1 : 0];
            for (int carrera = 1; carrera < 4; carrera++) fila.Add(g.Carrera == carrera ? 1 : 0);
            if (ingreso)
                for (int k = 1; k < niveles.Bloques.Length; k++) fila.Add(k == g.Nivel ? 1 : 0);
            if (interaccion)
                for (int k = 1; k < niveles.Bloques.Length; k++) fila.Add(k == g.Nivel ? g.Estructura : 0);
            celdas.Add(new(fila.ToArray(), grupo.Count(), grupo.Count(x => x.Evento(corte))));
        }
        return celdas.ToArray();
    }

    /// <summary>Calcula Fisher en F y OR en M para el umbral dado. Los modelos secundarios conservan las mismas filas.</summary>
    private Modelo Evaluar(Observacion[] f, Observacion[] m, Particion niveles, decimal? corte, bool secundarios, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string nombre = corte.HasValue ? $"Bajo < {corte.Value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}" : "Alto ≥ 9.0";
        var cruda = new Comparacion(Proporcion(f, 0, corte), Proporcion(f, 1, corte));
        int eventos = m.Count(x => x.Evento(corte));
        string[] etiquetas = ["Un solo progenitor", "Mujer", .. CarrerasManager.Permitidas.Skip(1),
            .. niveles.Bloques.Skip(1).Select(n => n.Nombre)];
        var reducido = secundarios ? motor.AjustarLogistica(ConstruirMatriz(m, niveles, corte, false, false), ct) : null;
        var sinIngreso = reducido is { Error: null } ? reducido.EstimarContraste(etiquetas[0], 1) : null;
        var principal = niveles.Bloques.Length < 2 ? Ajuste.Fallo("Se necesitan dos niveles de ingreso.")
            : motor.AjustarLogistica(ConstruirMatriz(m, niveles, corte, true, false), ct);
        if (principal.Error != null)
            return new(nombre, cruda, eventos, [], sinIngreso, null, principal.Error, reducido?.Error, principal.Error);
        var coeficientes = etiquetas.Select((e, k) => principal.EstimarContraste(e, k + 1)).ToArray();
        Interaccion? prueba = null;
        string? fallo = null;
        if (secundarios)
        {
            var ampliado = motor.AjustarLogistica(ConstruirMatriz(m, niveles, corte, true, true), ct);
            fallo = ampliado.Error;
            if (fallo == null) prueba = ProbarInteraccion(principal, ampliado, niveles);
        }
        return new(nombre, cruda, eventos, coeficientes, sinIngreso, prueba, null, reducido?.Error, fallo);
    }

    /// <summary>Compara verosimilitudes sobre M y muestra contrastes familiares por nivel solo con p global menor a 0.05.</summary>
    private static Interaccion ProbarInteraccion(Ajuste principal, Ajuste ampliado, Particion niveles)
    {
        double estadistico = Math.Max(0, 2 * (ampliado.LogL - principal.LogL));
        int gl = ampliado.Beta.Length - principal.Beta.Length;
        double p = Estadistica.Cola(estadistico, gl);
        List<Contraste> efectos = [];
        if (p < 0.05)
            for (int k = 0; k < niveles.Bloques.Length; k++)
                efectos.Add(ampliado.EstimarContraste(niveles.Bloques[k].Nombre,
                    k == 0 ? [1] : [1, principal.Beta.Length + k - 1]));
        return new(estadistico, gl, p, efectos.ToArray());
    }
}
