using System.Text.RegularExpressions;

namespace WuMgr.Core.Applications;

// A WUA label does not encode a publisher, version or architecture in the ProductID-PackageName form.
internal sealed partial record DcatIdentity(string? Name, string? Product, string? Family, PackageIdentityInfo? Full,
    string? Evidence, bool Conflict = false)
{
    [GeneratedRegex(@"^(?<id>[a-zA-Z0-9]{12})-(?<package>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex ProductPrefix();
    [GeneratedRegex(@"^[a-zA-Z0-9.-]{3,50}$", RegexOptions.CultureInvariant)]
    private static partial Regex PackageName();

    private static DcatIdentity Parse(string text)
    {
        text = text.Trim();
        var prefix = ProductPrefix().Match(text);
        string label = prefix.Success ? prefix.Groups["package"].Value : text;
        var full = ApplicationCatalog.FullNameIn(label);
        if (prefix.Success && full != null && !ApplicationCatalog.Equal(full.FullName, label))
            return new(null, null, null, null, null);
        string? family = full?.Family ?? ApplicationCatalog.FamilyInTitle(label);
        string? name = full?.Name ?? family?.Split('_')[0] ?? (PackageName().IsMatch(label) ? label : null);
        string? product = prefix.Success && name != null ? prefix.Groups["id"].Value.ToUpperInvariant() : null;
        return new(name, product, family, full, full != null ? "Package full name in WUA title" :
            family != null ? "Exact PFN in WUA title" : product != null ? "WUA ProductID-PackageName title" : null);
    }

    internal static DcatIdentity Read(OfferMetadata metadata)
    {
        var title = Parse(metadata.Title);
        var labels = metadata.Categories.Where(c => ApplicationCatalog.Equal(c.Type, "Application"))
            .Select(c => Parse(c.Name)).Where(x => x.Product != null).ToArray();
        if (labels.Length == 0) return title;
        var category = labels[0];
        var explicitFamilies = labels.Select(x => x.Family).Append(title.Family).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(2);
        bool disagrees = explicitFamilies.Count() > 1 || labels.Any(x => !ApplicationCatalog.Equal(x.Product, category.Product) || !ApplicationCatalog.Equal(x.Name, category.Name)) ||
            title.Product != null && !ApplicationCatalog.Equal(title.Product, category.Product) ||
            title.Name != null && !ApplicationCatalog.Equal(title.Name, category.Name);
        if (disagrees) return new(null, null, null, null, "Conflicting WUA title and application category", true);
        return new(title.Name ?? category.Name, category.Product, title.Family ?? category.Family, title.Full,
            title.Product == null ? "WUA application category label" : "WUA title and application category agree");
    }
}

public sealed record RegisteredDependency(string ParentFullName, PackageIdentityInfo Identity);

internal sealed class RegistrationIndex
{
    private readonly ILookup<string,RegisteredPackage> families;
    private readonly ILookup<string,PackageIdentityInfo> names;

    internal RegistrationIndex(PackageInventory? inventory)
    {
        var packages = inventory?.Packages ?? [];
        families = packages.ToLookup(p => p.Identity.Family, StringComparer.OrdinalIgnoreCase);
        names = packages.SelectMany(p => p.Dependencies.Prepend(p.Identity))
            .ToLookup(i => i.Name, StringComparer.OrdinalIgnoreCase);
    }

    internal static string? Only(IEnumerable<string> values)
    {
        var found = values.Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return found.Length == 1 ? found[0] : null;
    }
    internal string? UniqueFamily(string? name) => name == null ? null : Only(names[name].Select(i => i.Family));

    internal static bool SameTarget(PackageIdentityInfo local, PackageIdentityInfo offer) =>
        ApplicationCatalog.Equal(local.Architecture, offer.Architecture) && ApplicationCatalog.Equal(local.ResourceId, offer.ResourceId);
    internal static bool R1Target(RegisteredPackage p) => p.Kind == "Main" && p.Identity.Architecture is "x64" or "arm64" ||
        p.Kind == "Bundle" && p.Identity.Architecture == "neutral";

    internal IEnumerable<RegisteredPackage> Matching(string? family, PackageIdentityInfo? full)
    {
        if (family == null) return [];
        return full == null ? families[family] : families[family].Where(p => SameTarget(p.Identity, full));
    }

    internal IEnumerable<RegisteredDependency> Dependencies(AppOffer parent, AppOffer child)
    {
        return Matching(parent.Family, parent.PackageIdentity).SelectMany(p => p.Dependencies
            .Where(d => ApplicationCatalog.Equal(d.Name, child.PackageName) &&
                (child.Family == null || ApplicationCatalog.Equal(d.Family, child.Family)) &&
                (child.PackageIdentity == null || SameTarget(d, child.PackageIdentity)))
            .Select(d => new RegisteredDependency(p.Identity.FullName, d))).Distinct();
    }

    internal bool MayDeclareOtherFamily(AppOffer parent, AppOffer child, string family)
    {
        if (parent.Family != null || parent.PackageName == null) return false;
        return names[parent.PackageName].Select(i => i.Family).Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(f => Dependencies(parent with { Family = f }, child))
            .Any(d => !ApplicationCatalog.Equal(d.Identity.Family, family));
    }

    internal AppOffer Apply(AppOffer node)
    {
        var packages = Matching(node.Family, node.PackageIdentity);
        if (node.PackageIdentity == null && ApplicationCatalog.ReferenceRole(node.Revision) != null)
            packages = packages.Where(R1Target);
        return node with { CurrentVersion = Only(packages.Select(p => p.Identity.Version)), PackageKind = Only(packages.Select(p => p.Kind)) };
    }
}
