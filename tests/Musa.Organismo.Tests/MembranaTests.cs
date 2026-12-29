using System.Reflection;
using Musa.Catalogo.Application;
using Musa.Catalogo.Contracts;
using Musa.Ventas.Application;
using Musa.Ventas.Contracts;

namespace Musa.Organismo.Tests;

/// <summary>
/// DTO contra entidad (lección 2 del curso de Web API) como LEY 5 del organismo: por la membrana salen DTOs y hormonas,
/// nunca entidades. La entidad guarda reglas y puede cambiar con la base; el DTO es el contrato con quien llama y no debe
/// cambiar por accidente. Si un caso de uso empieza a devolver una entidad del dominio, el cliente queda atado a las tablas.
/// </summary>
public sealed class MembranaTests
{
    private static readonly Assembly[] Aplicaciones = [typeof(CatalogarObraHandler).Assembly, typeof(CrearPedidoHandler).Assembly];
    private static readonly Assembly[] Membranas = [typeof(ICatalogoApi).Assembly, typeof(PedidoCreado).Assembly];

    private static bool EsDelDominio(Type t) => t.Namespace?.EndsWith(".Domain", StringComparison.Ordinal) == true;

    /// <summary>El tipo y todo lo que lleva adentro: argumentos genéricos (Result&lt;T&gt;, IReadOnlyList&lt;T&gt;) y propiedades públicas.</summary>
    private static IEnumerable<Type> Alcanzables(Type tipo, HashSet<Type>? vistos = null)
    {
        vistos ??= [];
        if (!vistos.Add(tipo) || tipo.Namespace?.StartsWith("System", StringComparison.Ordinal) == true && !tipo.IsGenericType) yield break;
        yield return tipo;
        var hijos = tipo.GetGenericArguments()
            .Concat(tipo.Namespace?.StartsWith("Musa", StringComparison.Ordinal) == true
                ? tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType)
                : []);
        foreach (var hijo in hijos)
            foreach (var t in Alcanzables(hijo, vistos)) yield return t;
    }

    [Fact]
    public void Ningun_caso_de_uso_devuelve_una_entidad()
    {
        var fugas = Aplicaciones.SelectMany(a => a.GetExportedTypes())
            .SelectMany(h => h.GetMethods().Where(m => m.Name == "ManejarAsync").Select(m => (Handler: h.Name, m.ReturnType)))
            .SelectMany(x => Alcanzables(x.ReturnType).Where(EsDelDominio).Select(t => $"{x.Handler} → {t.Name}"))
            .Distinct().ToList();
        Assert.Empty(fugas);
    }

    [Fact]
    public void Las_membranas_no_conocen_el_dominio() =>
        Assert.All(Membranas, m => Assert.DoesNotContain(m.GetReferencedAssemblies(), r => r.Name!.EndsWith(".Domain", StringComparison.Ordinal)));

    [Fact]
    public void Los_contratos_de_la_membrana_son_records_inmutables()
    {
        // Un record sellado sin setters públicos: quien recibe un DTO no puede cambiarlo, y agregar un campo al final no rompe a nadie.
        var mutables = Membranas.SelectMany(m => m.GetExportedTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.GetMethod("<Clone>$") is not null)
            .Where(t => !t.IsSealed || t.GetProperties().Any(p => p.SetMethod is { IsPublic: true } s && !s.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit")))
            .Select(t => t.Name).ToList();
        Assert.Empty(mutables);
    }
}
