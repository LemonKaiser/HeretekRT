using System.Text.RegularExpressions;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Dataset;
using Robust.Shared.Random;
using Robust.Shared.Prototypes;
using Robust.Shared.Enums;

namespace Content.Shared.Humanoid
{
    /// <summary>
    /// Figure out how to name a humanoid with these extensions.
    /// </summary>
    public sealed partial class NamingSystem : EntitySystem
    {
        private static readonly ProtoId<SpeciesPrototype> HumanId = "Human";
        private const string GeneratedNameKey = @"names-[a-z][a-z-]+-dataset-[0-9]+";
        private static readonly Regex StoredNameKeys = new(
            $@"\A(?<first>{GeneratedNameKey})(?:(?<separator>[ -])(?<second>{GeneratedNameKey}))?\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        [Dependency] private IRobustRandom _random = default!;
        [Dependency] private IPrototypeManager _prototypeManager = default!;

        public string GetName(string species, Gender? gender = null)
        {
            // if they have an old species or whatever just fall back to human I guess?
            // Some downstream is probably gonna have this eventually but then they can deal with fallbacks.
            if (!_prototypeManager.TryIndex(species, out SpeciesPrototype? speciesProto))
            {
                speciesProto = _prototypeManager.Index(HumanId);
                Log.Warning($"Unable to find species {species} for name, falling back to Human");
            }

            switch (speciesProto.Naming)
            {
                case SpeciesNaming.First:
                    return Loc.GetString("namepreset-first",
                        ("first", GetFirstName(speciesProto, gender)));
                // Start of Nyano - Summary: for Oni naming
                case SpeciesNaming.LastNoFirst:
                    return Loc.GetString("namepreset-lastnofirst",
                        ("first", GetFirstName(speciesProto, gender)), ("last", GetLastName(speciesProto)));
                // End of Nyano - Summary: for Oni naming
                case SpeciesNaming.TheFirstofLast:
                    return Loc.GetString("namepreset-thefirstoflast",
                        ("first", GetFirstName(speciesProto, gender)), ("last", GetLastName(speciesProto)));
                case SpeciesNaming.FirstDashFirst:
                    return Loc.GetString("namepreset-firstdashfirst",
                        ("first1", GetFirstName(speciesProto, gender)), ("first2", GetFirstName(speciesProto, gender)));
                case SpeciesNaming.FirstDashLast: // Goobstation
                    return Loc.GetString("namepreset-firstdashlast",
                        ("first", GetFirstName(speciesProto, gender)), ("last", GetLastName(speciesProto)));
                case SpeciesNaming.LastFirst: // DeltaV: Rodentia name scheme
                    return Loc.GetString("namepreset-lastfirst",
                        ("last", GetLastName(speciesProto)), ("first", GetFirstName(speciesProto, gender)));
                case SpeciesNaming.FirstLast:
                default:
                    return Loc.GetString("namepreset-firstlast",
                        ("first", GetFirstName(speciesProto, gender)), ("last", GetLastName(speciesProto)));
            }
        }

        public string GetFirstName(SpeciesPrototype speciesProto, Gender? gender = null)
        {
            switch (gender)
            {
                case Gender.Male:
                    return PickLocalizedDatasetValue(speciesProto.MaleFirstNames);
                case Gender.Female:
                    return PickLocalizedDatasetValue(speciesProto.FemaleFirstNames);
                default:
                    if (_random.Prob(0.5f))
                        return PickLocalizedDatasetValue(speciesProto.MaleFirstNames);
                    else
                        return PickLocalizedDatasetValue(speciesProto.FemaleFirstNames);
            }
        }

        public string GetLastName(SpeciesPrototype speciesProto)
        {
            return PickLocalizedDatasetValue(speciesProto.LastNames);
        }

        public static string RestoreStoredName(string name)
        {
            if (!name.StartsWith("names-", StringComparison.OrdinalIgnoreCase))
                return name;

            var matches = StoredNameKeys.Match(name);
            if (!matches.Success || !Robust.Shared.Localization.Loc.TryGetString(matches.Groups["first"].Value.ToLowerInvariant(), out var first))
                return name;

            var secondKey = matches.Groups["second"];
            if (!secondKey.Success)
                return first;

            return Robust.Shared.Localization.Loc.TryGetString(secondKey.Value.ToLowerInvariant(), out var second)
                ? first + matches.Groups["separator"].Value + second
                : name;
        }

        private string PickLocalizedDatasetValue(string datasetId)
        {
            if (_prototypeManager.TryIndex<LocalizedDatasetPrototype>(datasetId, out var localizedDataset))
                return Loc.GetString(_random.Pick(localizedDataset.Values));

            var dataset = _prototypeManager.Index<DatasetPrototype>(datasetId);
            var index = _random.Next(dataset.Values.Count);
            return DatasetLocalizationHelpers.GetLocalizedValue(dataset, index);
        }
    }
}
