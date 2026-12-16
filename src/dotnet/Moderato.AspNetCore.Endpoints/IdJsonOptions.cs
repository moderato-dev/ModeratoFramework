using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Moderato.Ids;
using Moderato.Ids.Json;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Adds the ID converters of every registered catalog to the minimal API JSON options.</summary>
internal sealed class IdJsonOptions(IEnumerable<IIdCatalog> catalogs) : IConfigureOptions<JsonOptions>
{
    public void Configure(JsonOptions options)
    {
        foreach (var catalog in catalogs)
            options.SerializerOptions.Converters.AddStronglyTypedIds(catalog);
    }
}
