using System.Linq;
using System.Text.RegularExpressions;
using Content.Shared._Forge.Barks;
using Content.Shared._Mono.Company;
using Content.Shared._NF.Bank;
using Content.Shared._WH40K.CharacterCreation;
using Content.Shared._WH40K.CharacterDescription;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.TTS;
using Content.Shared.Traits;
using Robust.Shared.Collections;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Preferences
{
    /// <summary>
    /// Character profile. Looks immutable, but uses non-immutable semantics internally for serialization/code sanity purposes.
    /// </summary>
    [DataDefinition]
    [Serializable, NetSerializable]
    public sealed partial class HumanoidCharacterProfile : ICharacterProfile
    {
        private static readonly Regex RestrictedNameRegex = new(@"[^A-Za-z\u00C0-\u017F\u0400-\u04FF '\-]");
        private static readonly Regex ICNameCaseRegex = new(@"^(?<word>\w)|\b(?<word>\w)(?=\w*$)");

        // Mono
        [NonSerialized]
        public Guid CharacterKey;

        public const int MaxNameLength = 32;
        public const int MaxLoadoutNameLength = 32;
        public const int MaxDescLength = 2048; // Mono 512<2048

        public const int DefaultBalance = -100_000;
        public const int MinBankBalance = -1_000_000;

        //private readonly Dictionary<string, JobPriority> _jobPriorities; // Frontier: commented out during merge.
        //private readonly List<string> _antagPreferences; // Frontier: commented out during merge.
        //private readonly List<string> _traitPreferences; // Frontier: commented out during merge.

        /// <summary>
        /// Job preferences for initial spawn.
        /// </summary>
        [DataField]
        private Dictionary<ProtoId<JobPrototype>, JobPriority> _jobPriorities = new()
        {
            {
                SharedGameTicker.FallbackOverflowJob, JobPriority.High
            }
        };

        /// <summary>
        /// Antags we have opted in to.
        /// </summary>
        [DataField]
        private HashSet<ProtoId<AntagPrototype>> _antagPreferences = new();

        /// <summary>
        /// Enabled traits.
        /// </summary>
        [DataField]
        private HashSet<ProtoId<TraitPrototype>> _traitPreferences = new();

        /// <summary>
        /// <see cref="_loadouts"/>
        /// </summary>
        public IReadOnlyDictionary<string, RoleLoadout> Loadouts => _loadouts;

        [DataField]
        private Dictionary<string, RoleLoadout> _loadouts = new();

        [DataField]
        public string Name { get; set; } = "John Doe";

        /// <summary>
        /// Detailed text that can appear for the character if <see cref="CCVars.FlavorText"/> is enabled.
        /// </summary>
        [DataField]
        public string FlavorText { get; set; } = string.Empty;

        [DataField]
        public string OocFlavorText { get; set; } = string.Empty;

        [DataField]
        public string CharacterFlavorText { get; set; } = string.Empty;

        [DataField]
        public string GreenFlavorText { get; set; } = string.Empty;

        [DataField]
        public string YellowFlavorText { get; set; } = string.Empty;

        [DataField]
        public string RedFlavorText { get; set; } = string.Empty;

        [DataField]
        public string TagsFlavorText { get; set; } = string.Empty;

        [DataField]
        public string LinksFlavorText { get; set; } = string.Empty;

        /// <summary>
        /// Whether OOC notes may be disclosed through the in-game inspection window.
        /// </summary>
        [DataField]
        public bool ShareOocFlavorText { get; set; } = true;

        /// <summary>
        /// Whether external links may be disclosed through the in-game inspection window.
        /// </summary>
        [DataField]
        public bool ShareLinksFlavorText { get; set; } = true;

        /// <summary>
        /// Whether roleplay preferences may be disclosed through the in-game inspection window.
        /// </summary>
        [DataField]
        public bool SharePreferencesFlavorText { get; set; } = true;

        /// <summary>
        /// Associated <see cref="SpeciesPrototype"/> for this profile.
        /// </summary>
        [DataField]
        public ProtoId<SpeciesPrototype> Species { get; set; } = SharedHumanoidAppearanceSystem.DefaultSpecies;

        [DataField]
        public int Age { get; set; } = 18;

        [DataField]
        public string CustomSpeciesName { get; private set; } = string.Empty;

        [DataField]
        public Sex Sex { get; private set; } = Sex.Male;

        [DataField]
        public Gender Gender { get; private set; } = Gender.Male;

        /// <summary>
        /// Selected voice used by text-to-speech.
        /// </summary>
        [DataField]
        public string Voice { get; private set; } = SharedHumanoidAppearanceSystem.DefaultVoice;

        /// <summary>
        /// Selected bark used to accompany in-character speech.
        /// </summary>
        [DataField]
        public string BarkVoice { get; private set; } = SharedHumanoidAppearanceSystem.DefaultBarkVoice;

        [DataField] // Frontier: Bank balance
        public int BankBalance { get; private set; } = DefaultBalance; // Frontier: Bank balance

        /// <summary>
        /// <see cref="Appearance"/>
        /// </summary>
        public ICharacterAppearance CharacterAppearance => Appearance;

        /// <summary>
        /// Stores markings, eye colors, etc for the profile.
        /// </summary>
        [DataField]
        public HumanoidCharacterAppearance Appearance { get; set; } = new();

        /// <summary>
        /// When spawning into a round what's the preferred spot to spawn.
        /// </summary>
        [DataField]
        public SpawnPriorityPreference SpawnPriority { get; private set; } = SpawnPriorityPreference.None;

        /// <summary>
        /// <see cref="_jobPriorities"/>
        /// </summary>
        public IReadOnlyDictionary<ProtoId<JobPrototype>, JobPriority> JobPriorities => _jobPriorities;

        /// <summary>
        /// <see cref="_antagPreferences"/>
        /// </summary>
        public IReadOnlySet<ProtoId<AntagPrototype>> AntagPreferences => _antagPreferences;

        /// <summary>
        /// <see cref="_traitPreferences"/>
        /// </summary>
        public IReadOnlySet<ProtoId<TraitPrototype>> TraitPreferences => _traitPreferences;

        /// <summary>
        /// If we're unable to get one of our preferred jobs do we spawn as a fallback job or do we stay in lobby.
        /// </summary>
        [DataField]
        public PreferenceUnavailableMode PreferenceUnavailable { get; private set; } =
            PreferenceUnavailableMode.SpawnAsOverflow;

        /// <summary>
        /// The company affiliation of the character
        /// </summary>
        [DataField]
        public string Company { get; private set; } = "None";

        // Mono start
        [DataField]
        public List<string> Flags { get; private set; } = [];

        [DataField]
        public List<PersistentProfileComponent> Components { get; private set; } = [];

        [DataField]
        public List<PersistentProfileItem> Items { get; private set; } = [];
        // Mono end

        /// <summary>
        /// Selections from the WH40K introductory character creation.
        /// They are persisted now but do not have gameplay effects yet.
        /// </summary>
        [DataField]
        public Wh40kCharacterBuild Wh40kBuild { get; private set; } = new();

        [DataField]
        public Wh40kSpeechStyle SpeechStyle { get; private set; }

        public HumanoidCharacterProfile(
            string name,
            string flavortext,
            string species,
            int age,
            Sex sex,
            Gender gender,
            int bankBalance,
            HumanoidCharacterAppearance appearance,
            SpawnPriorityPreference spawnPriority,
            Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities,
            PreferenceUnavailableMode preferenceUnavailable,
            HashSet<ProtoId<AntagPrototype>> antagPreferences,
            HashSet<ProtoId<TraitPrototype>> traitPreferences,
            Dictionary<string, RoleLoadout> loadouts,
            string company = "None",
            Wh40kCharacterBuild? wh40kBuild = null,
            IEnumerable<string>? flags = null, // Mono
            IEnumerable<PersistentProfileComponent>? components = null, // Mono
            IEnumerable<PersistentProfileItem>? items = null,
            string customSpeciesName = "") // Mono
        {
            Name = name;
            FlavorText = flavortext;
            Species = species;
            CustomSpeciesName = customSpeciesName;
            Age = age;
            Sex = sex;
            Gender = gender;
            BankBalance = bankBalance;
            Appearance = appearance;
            SpawnPriority = spawnPriority;
            _jobPriorities = jobPriorities;
            PreferenceUnavailable = preferenceUnavailable;
            _antagPreferences = antagPreferences;
            _traitPreferences = traitPreferences;
            _loadouts = loadouts;
            Company = company;
            Wh40kBuild = wh40kBuild?.Clone() ?? new Wh40kCharacterBuild();
            // Mono start
            Flags = flags is null ? [] : [..flags];
            Components = components is null ? [] : [..components];
            Items = items is null ? [] : [..items];
            // Mono end
        }

        /// <summary>Copy constructor but with overridable references (to prevent useless copies)</summary>
        private HumanoidCharacterProfile(
            HumanoidCharacterProfile other,
            Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities,
            HashSet<ProtoId<AntagPrototype>> antagPreferences,
            HashSet<ProtoId<TraitPrototype>> traitPreferences,
            Dictionary<string, RoleLoadout> loadouts)
            : this(other.Name, other.FlavorText, other.Species, other.Age, other.Sex, other.Gender, other.BankBalance, other.Appearance, other.SpawnPriority,
                jobPriorities, other.PreferenceUnavailable, antagPreferences, traitPreferences, loadouts, other.Company, other.Wh40kBuild,
                other.Flags, other.Components, other.Items, other.CustomSpeciesName) // Mono
        {
            Voice = other.Voice;
            BarkVoice = other.BarkVoice;
            SpeechStyle = other.SpeechStyle;
            MarkingGlow = new(other.MarkingGlow);
            OocFlavorText = other.OocFlavorText;
            CharacterFlavorText = other.CharacterFlavorText;
            GreenFlavorText = other.GreenFlavorText;
            YellowFlavorText = other.YellowFlavorText;
            RedFlavorText = other.RedFlavorText;
            TagsFlavorText = other.TagsFlavorText;
            LinksFlavorText = other.LinksFlavorText;
            ShareOocFlavorText = other.ShareOocFlavorText;
            ShareLinksFlavorText = other.ShareLinksFlavorText;
            SharePreferencesFlavorText = other.SharePreferencesFlavorText;
        }

        /// <summary>Copy constructor</summary>
        public HumanoidCharacterProfile(HumanoidCharacterProfile other)
            : this(other.Name,
                other.FlavorText,
                other.Species,
                other.Age,
                other.Sex,
                other.Gender,
                other.BankBalance,
                other.Appearance.Clone(),
                other.SpawnPriority,
                new Dictionary<ProtoId<JobPrototype>, JobPriority>(other.JobPriorities),
                other.PreferenceUnavailable,
                new HashSet<ProtoId<AntagPrototype>>(other.AntagPreferences),
                new HashSet<ProtoId<TraitPrototype>>(other.TraitPreferences),
                new Dictionary<string, RoleLoadout>(other.Loadouts),
                other.Company,
                other.Wh40kBuild,
                other.Flags, // Mono
                other.Components, // Mono
                other.Items,
                other.CustomSpeciesName) // Mono
        {
            Voice = other.Voice;
            BarkVoice = other.BarkVoice;
            SpeechStyle = other.SpeechStyle;
            MarkingGlow = new(other.MarkingGlow);
            OocFlavorText = other.OocFlavorText;
            CharacterFlavorText = other.CharacterFlavorText;
            GreenFlavorText = other.GreenFlavorText;
            YellowFlavorText = other.YellowFlavorText;
            RedFlavorText = other.RedFlavorText;
            TagsFlavorText = other.TagsFlavorText;
            LinksFlavorText = other.LinksFlavorText;
            ShareOocFlavorText = other.ShareOocFlavorText;
            ShareLinksFlavorText = other.ShareLinksFlavorText;
            SharePreferencesFlavorText = other.SharePreferencesFlavorText;
            CharacterKey = other.CharacterKey; // Mono
        }

        /// <summary>
        ///     Get the default humanoid character profile, using internal constant values.
        ///     Defaults to <see cref="SharedHumanoidAppearanceSystem.DefaultSpecies"/> for the species.
        /// </summary>
        /// <returns></returns>
        public HumanoidCharacterProfile()
        {
        }

        /// <summary>
        ///     Return a default character profile, based on species.
        /// </summary>
        /// <param name="species">The species to use in this default profile. The default species is <see cref="SharedHumanoidAppearanceSystem.DefaultSpecies"/>.</param>
        /// <returns>Humanoid character profile with default settings.</returns>
        public static HumanoidCharacterProfile DefaultWithSpecies(string? species = null)
        {
            return new()
            {
                Species = species == null ? SharedHumanoidAppearanceSystem.DefaultSpecies : new ProtoId<SpeciesPrototype>(species),
                Appearance = HumanoidCharacterAppearance.DefaultWithSpecies(species ?? SharedHumanoidAppearanceSystem.DefaultSpecies.Id),
            };
        }

        // TODO: This should eventually not be a visual change only.
        public static HumanoidCharacterProfile Random(HashSet<string>? ignoredSpecies = null, int balance = DefaultBalance)
        {
            var prototypeManager = IoCManager.Resolve<IPrototypeManager>();
            var random = IoCManager.Resolve<IRobustRandom>();

            var species = random.Pick(prototypeManager
                .EnumeratePrototypes<SpeciesPrototype>()
                .Where(x => ignoredSpecies == null ? x.RoundStart : x.RoundStart && !ignoredSpecies.Contains(x.ID))
                .ToArray()
            ).ID;

            return RandomWithSpecies(species: species, balance: balance);
        }

        public static HumanoidCharacterProfile RandomWithSpecies(string? species = null, int balance = DefaultBalance)
        {
            species ??= SharedHumanoidAppearanceSystem.DefaultSpecies.Id;
            var prototypeManager = IoCManager.Resolve<IPrototypeManager>();
            var random = IoCManager.Resolve<IRobustRandom>();

            var sex = Sex.Unsexed;
            var age = 18;
            if (prototypeManager.TryIndex<SpeciesPrototype>(species, out var speciesPrototype))
            {
                sex = random.Pick(speciesPrototype.Sexes);
                age = random.Next(speciesPrototype.MinAge, speciesPrototype.OldAge); // people don't look and keep making 119 year old characters with zero rp, cap it at middle aged
            }

            var gender = Gender.Epicene;

            switch (sex)
            {
                case Sex.Male:
                    gender = Gender.Male;
                    break;
                case Sex.Female:
                    gender = Gender.Female;
                    break;
            }

            var name = GetName(species, gender);
            var barkVoice = SharedHumanoidAppearanceSystem.DefaultBarkVoice;
            var availableBarks = prototypeManager
                .EnumeratePrototypes<BarkPrototype>()
                .Where(bark => bark.RoundStart)
                .ToArray();

            if (availableBarks.Length > 0)
                barkVoice = random.Pick(availableBarks).ID;

            return new HumanoidCharacterProfile()
            {
                Name = name,
                Sex = sex,
                Age = age,
                Gender = gender,
                Species = species,
                Voice = SharedHumanoidAppearanceSystem.DefaultSexVoice[sex],
                BarkVoice = barkVoice,
                Appearance = HumanoidCharacterAppearance.Random(species, sex),
            };
        }

        public HumanoidCharacterProfile WithName(string name)
        {
            return new(this) { Name = name };
        }

        public HumanoidCharacterProfile WithFlavorText(string flavorText)
        {
            return new(this) { FlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithOocFlavorText(string flavorText)
        {
            return new(this) { OocFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithCharacterFlavorText(string flavorText)
        {
            return new(this) { CharacterFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithGreenFlavorText(string flavorText)
        {
            return new(this) { GreenFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithYellowFlavorText(string flavorText)
        {
            return new(this) { YellowFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithRedFlavorText(string flavorText)
        {
            return new(this) { RedFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithTagsFlavorText(string flavorText)
        {
            return new(this) { TagsFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithLinksFlavorText(string flavorText)
        {
            return new(this) { LinksFlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithShareOocFlavorText(bool share)
        {
            return new(this) { ShareOocFlavorText = share };
        }

        public HumanoidCharacterProfile WithShareLinksFlavorText(bool share)
        {
            return new(this) { ShareLinksFlavorText = share };
        }

        public HumanoidCharacterProfile WithSharePreferencesFlavorText(bool share)
        {
            return new(this) { SharePreferencesFlavorText = share };
        }

        public HumanoidCharacterProfile WithAge(int age)
        {
            return new(this) { Age = age };
        }

        public HumanoidCharacterProfile WithSex(Sex sex)
        {
            return new(this) { Sex = sex };
        }

        public HumanoidCharacterProfile WithGender(Gender gender)
        {
            return new(this) { Gender = gender };
        }

        public HumanoidCharacterProfile WithVoice(string voice)
        {
            return new(this) { Voice = voice };
        }

        public HumanoidCharacterProfile WithBarkVoice(string barkVoice)
        {
            return new(this) { BarkVoice = barkVoice };
        }

        public HumanoidCharacterProfile WithSpeechStyle(Wh40kSpeechStyle style)
        {
            return new(this) { SpeechStyle = style.Validated() };
        }

        // Frontier: this is probably an issue and should be removed.
        public HumanoidCharacterProfile WithBankBalance(int bankBalance)
        {
            return new(this) { BankBalance = bankBalance };
        }
        // End Frontier

        public HumanoidCharacterProfile WithSpecies(string species)
        {
            return new(this) { Species = species };
        }

        public HumanoidCharacterProfile WithCustomSpeciesName(string name) // Starlight
        {
            return new(this) { CustomSpeciesName = name };
        }

        public HumanoidCharacterProfile WithCharacterAppearance(HumanoidCharacterAppearance appearance)
        {
            return new(this) { Appearance = appearance };
        }

        public HumanoidCharacterProfile WithSpawnPriorityPreference(SpawnPriorityPreference spawnPriority)
        {
            return new(this) { SpawnPriority = spawnPriority };
        }

        public HumanoidCharacterProfile WithJobPriorities(IEnumerable<KeyValuePair<ProtoId<JobPrototype>, JobPriority>> jobPriorities)
        {
            var dictionary = new Dictionary<ProtoId<JobPrototype>, JobPriority>(jobPriorities);
            var hasHighPrority = false;

            foreach (var (key, value) in dictionary)
            {
                if (value == JobPriority.Never)
                    dictionary.Remove(key);
                else if (value != JobPriority.High)
                    continue;

                if (hasHighPrority)
                    dictionary[key] = JobPriority.Medium;

                hasHighPrority = true;
            }

            return new(this)
            {
                _jobPriorities = dictionary
            };
        }

        public HumanoidCharacterProfile WithJobPriority(ProtoId<JobPrototype> jobId, JobPriority priority)
        {
            var dictionary = new Dictionary<ProtoId<JobPrototype>, JobPriority>(_jobPriorities);
            if (priority == JobPriority.Never)
            {
                dictionary.Remove(jobId);
            }
            else if (priority == JobPriority.High)
            {
                // There can only ever be one high priority job.
                foreach (var (job, value) in dictionary)
                {
                    if (value == JobPriority.High)
                        dictionary[job] = JobPriority.Medium;
                }

                dictionary[jobId] = priority;
            }
            else
            {
                dictionary[jobId] = priority;
            }

            return new(this)
            {
                _jobPriorities = dictionary,
            };
        }

        public HumanoidCharacterProfile WithPreferenceUnavailable(PreferenceUnavailableMode mode)
        {
            return new(this) { PreferenceUnavailable = mode };
        }

        public HumanoidCharacterProfile WithCompany(string company)
        {
            return new(this) { Company = company };
        }

        // Mono start
        public HumanoidCharacterProfile WithPersistentData(
            IEnumerable<string> flags,
            IEnumerable<PersistentProfileComponent> components,
            IEnumerable<PersistentProfileItem> items)
        {
            return new(this)
            {
                Flags = [..flags],
                Components = [..components],
                Items = [..items],
            };
        }
        // Mono end

        public HumanoidCharacterProfile WithWh40kCharacterBuild(Wh40kCharacterBuild build)
        {
            return new(this) { Wh40kBuild = build.Clone() };
        }

        public HumanoidCharacterProfile WithAntagPreferences(IEnumerable<ProtoId<AntagPrototype>> antagPreferences)
        {
            return new(this)
            {
                _antagPreferences = new (antagPreferences),
            };
        }

        public HumanoidCharacterProfile WithAntagPreference(ProtoId<AntagPrototype> antagId, bool pref)
        {
            var list = new HashSet<ProtoId<AntagPrototype>>(_antagPreferences);
            if (pref)
            {
                list.Add(antagId);
            }
            else
            {
                list.Remove(antagId);
            }

            return new(this)
            {
                _antagPreferences = list,
            };
        }

        public HumanoidCharacterProfile WithTraitPreference(ProtoId<TraitPrototype> traitId, IPrototypeManager protoManager)
        {
            // null category is assumed to be default.
            if (!protoManager.TryIndex(traitId, out var traitProto))
                return new(this);

            var category = traitProto.Category;

            // Category not found so dump it.
            TraitCategoryPrototype? traitCategory = null;

            if (category != null && !protoManager.TryIndex(category, out traitCategory))
                return new(this);

            var list = new HashSet<ProtoId<TraitPrototype>>(_traitPreferences) { traitId };

            if (traitCategory == null || traitCategory.MaxTraitPoints < 0)
            {
                return new(this)
                {
                    _traitPreferences = list,
                };
            }

            var count = 0;
            foreach (var trait in list)
            {
                // If trait not found or another category don't count its points.
                if (!protoManager.TryIndex<TraitPrototype>(trait, out var otherProto) ||
                    otherProto.Category != traitCategory)
                {
                    continue;
                }

                count += otherProto.Cost;
            }

            if (count > traitCategory.MaxTraitPoints && traitProto.Cost != 0)
            {
                return new(this);
            }

            return new(this)
            {
                _traitPreferences = list,
            };
        }

        public HumanoidCharacterProfile WithoutTraitPreference(ProtoId<TraitPrototype> traitId, IPrototypeManager protoManager)
        {
            var list = new HashSet<ProtoId<TraitPrototype>>(_traitPreferences);
            list.Remove(traitId);

            return new(this)
            {
                _traitPreferences = list,
            };
        }

        /// <summary>
        ///     Replaces the stored trait preferences while keeping all other profile data intact.
        ///     Used by the first-character onboarding to preserve the same trait data as the normal editor.
        /// </summary>
        public HumanoidCharacterProfile WithTraitPreferences(IEnumerable<ProtoId<TraitPrototype>> traitIds)
        {
            return new(this)
            {
                _traitPreferences = new HashSet<ProtoId<TraitPrototype>>(traitIds),
            };
        }

        public HumanoidCharacterProfile WithoutAllTraitPreferences()
        {
            return new(this)
            {
                _traitPreferences = new HashSet<ProtoId<TraitPrototype>>(),
            };
        }

        public string Summary =>
            Loc.GetString(
                "humanoid-character-profile-summary",
                ("name", Name),
                ("gender", Gender.ToString().ToLowerInvariant()),
                ("age", Age)
            );

        // Frontier
        public string BankBalanceText => BankSystemExtensions.ToSpesoString(BankBalance);

        public bool MemberwiseEquals(ICharacterProfile maybeOther)
        {
            if (maybeOther is not HumanoidCharacterProfile other) return false;
            if (Name != other.Name) return false;
            if (Age != other.Age) return false;
            if (Sex != other.Sex) return false;
            if (Gender != other.Gender) return false;
            if (BankBalance != other.BankBalance) return false;
            if (PreferenceUnavailable != other.PreferenceUnavailable) return false;
            if (SpawnPriority != other.SpawnPriority) return false;
            if (Species != other.Species) return false;
            if (CustomSpeciesName != other.CustomSpeciesName) return false; // Starlight
            if (Company != other.Company) return false;
            if (!Flags.SequenceEqual(other.Flags)) return false; // Mono
            if (!Components.SequenceEqual(other.Components)) return false; // Mono
            if (!Items.SequenceEqual(other.Items)) return false; // Mono
            if (Voice != other.Voice) return false;
            if (BarkVoice != other.BarkVoice) return false;
            if (SpeechStyle != other.SpeechStyle) return false;
            if (!MarkingGlowEqual(other)) return false;
            if (!Wh40kBuild.Equals(other.Wh40kBuild)) return false;
            if (!_jobPriorities.SequenceEqual(other._jobPriorities)) return false;
            if (!_antagPreferences.SequenceEqual(other._antagPreferences)) return false;
            if (!_traitPreferences.SequenceEqual(other._traitPreferences)) return false;
            if (FlavorText != other.FlavorText) return false;
            if (OocFlavorText != other.OocFlavorText) return false;
            if (CharacterFlavorText != other.CharacterFlavorText) return false;
            if (GreenFlavorText != other.GreenFlavorText) return false;
            if (YellowFlavorText != other.YellowFlavorText) return false;
            if (RedFlavorText != other.RedFlavorText) return false;
            if (TagsFlavorText != other.TagsFlavorText) return false;
            if (LinksFlavorText != other.LinksFlavorText) return false;
            if (ShareOocFlavorText != other.ShareOocFlavorText) return false;
            if (ShareLinksFlavorText != other.ShareLinksFlavorText) return false;
            if (SharePreferencesFlavorText != other.SharePreferencesFlavorText) return false;
            if (!Appearance.MemberwiseEquals(other.Appearance)) return false;

            // Compare loadouts
            if (Loadouts.Count != other.Loadouts.Count)
                return false;

            foreach (var (key, loadout) in Loadouts)
            {
                if (!other.Loadouts.TryGetValue(key, out var otherLoadout))
                    return false;

                if (loadout != otherLoadout)
                    return false;
            }

            return true;
        }

        public void EnsureValid(ICommonSession session, IDependencyCollection collection)
        {
            var configManager = collection.Resolve<IConfigurationManager>();
            var prototypeManager = collection.Resolve<IPrototypeManager>();

            if (!prototypeManager.TryIndex(Species, out var speciesPrototype) || speciesPrototype.RoundStart == false)
            {
                Species = SharedHumanoidAppearanceSystem.DefaultSpecies;
                speciesPrototype = prototypeManager.Index(Species);
            }

            var sex = Sex switch
            {
                Sex.Male => Sex.Male,
                Sex.Female => Sex.Female,
                Sex.Unsexed => Sex.Unsexed,
                _ => Sex.Male // Invalid enum values.
            };

            // ensure the species can be that sex and their age fits the founds
            if (!speciesPrototype.Sexes.Contains(sex))
                sex = speciesPrototype.Sexes[0];

            var age = Math.Clamp(Age, speciesPrototype.MinAge, speciesPrototype.MaxAge);

            var gender = Gender switch
            {
                Gender.Epicene => Gender.Epicene,
                Gender.Female => Gender.Female,
                Gender.Male => Gender.Male,
                Gender.Neuter => Gender.Neuter,
                _ => Gender.Epicene // Invalid enum values.
            };

            string name;
            if (string.IsNullOrEmpty(Name))
            {
                name = GetName(Species, gender);
            }
            else
            {
                name = NamingSystem.RestoreStoredName(Name);
                if (name.Length > MaxNameLength)
                    name = name[..MaxNameLength];
            }

            name = name.Trim();

            if (configManager.GetCVar(CCVars.RestrictedNames) && Species != "IPC")
            {
                name = RestrictedNameRegex.Replace(name, string.Empty);
            }

            if (configManager.GetCVar(CCVars.ICNameCase))
            {
                // This regex replaces the first character of the first and last words of the name with their uppercase version
                name = ICNameCaseRegex.Replace(name, m => m.Groups["word"].Value.ToUpper());
            }

            if (string.IsNullOrEmpty(name))
            {
                name = GetName(Species, gender);
            }

            var flavortext = SanitizeAndTruncate(FlavorText, MaxDescLength);

            var oocFlavorText = SanitizeMarkupAndTruncate(OocFlavorText, configManager.GetCVar(CCVars.OocFlavorTextLength));
            var characterFlavorText = SanitizeMarkupAndTruncate(CharacterFlavorText, configManager.GetCVar(CCVars.CharacterDescriptionLength));
            var greenFlavorText = SanitizeMarkupAndTruncate(GreenFlavorText, configManager.GetCVar(CCVars.GreenPreferencesLength));
            var yellowFlavorText = SanitizeMarkupAndTruncate(YellowFlavorText, configManager.GetCVar(CCVars.YellowPreferencesLength));
            var redFlavorText = SanitizeMarkupAndTruncate(RedFlavorText, configManager.GetCVar(CCVars.RedPreferencesLength));
            var tagsFlavorText = FormatTags(SanitizeAndTruncate(TagsFlavorText, configManager.GetCVar(CCVars.FlavorTagsLength)));
            var linksFlavorText = SanitizeAndTruncate(LinksFlavorText, configManager.GetCVar(CCVars.FlavorLinksLength));

            // Frontier
            // Allow negative debt balances down to MinBankBalance.
            var bankBalance = Math.Clamp(BankBalance, MinBankBalance, int.MaxValue);
            // End Frontier

            var appearance = HumanoidCharacterAppearance.EnsureValid(Appearance, Species, Sex);
            var voice = Voice;
            if (!prototypeManager.TryIndex<TTSVoicePrototype>(voice, out var voicePrototype) ||
                !CanHaveVoice(voicePrototype, sex))
            {
                voice = SharedHumanoidAppearanceSystem.DefaultSexVoice[sex];
            }

            var barkVoice = BarkVoice;
            if (!prototypeManager.TryIndex<BarkPrototype>(barkVoice, out var barkPrototype) || !barkPrototype.RoundStart)
                barkVoice = SharedHumanoidAppearanceSystem.DefaultBarkVoice;

            var prefsUnavailableMode = PreferenceUnavailable switch
            {
                PreferenceUnavailableMode.StayInLobby => PreferenceUnavailableMode.StayInLobby,
                PreferenceUnavailableMode.SpawnAsOverflow => PreferenceUnavailableMode.SpawnAsOverflow,
                _ => PreferenceUnavailableMode.StayInLobby // Invalid enum values.
            };

            var spawnPriority = SpawnPriority switch
            {
                SpawnPriorityPreference.None => SpawnPriorityPreference.None,
                SpawnPriorityPreference.Arrivals => SpawnPriorityPreference.Arrivals,
                SpawnPriorityPreference.Cryosleep => SpawnPriorityPreference.Cryosleep,
                _ => SpawnPriorityPreference.None // Invalid enum values.
            };

            var priorities = new Dictionary<ProtoId<JobPrototype>, JobPriority>(JobPriorities
                .Where(p => prototypeManager.TryIndex<JobPrototype>(p.Key, out var job) && job.SetPreference && p.Value switch
                {
                    JobPriority.Never => false, // Drop never since that's assumed default.
                    JobPriority.Low => true,
                    JobPriority.Medium => true,
                    JobPriority.High => true,
                    _ => false
                }));

            var hasHighPrio = false;
            foreach (var (key, value) in priorities)
            {
                if (value != JobPriority.High)
                    continue;

                if (hasHighPrio)
                    priorities[key] = JobPriority.Medium;
                hasHighPrio = true;
            }

            var antags = AntagPreferences
                .Where(id => prototypeManager.TryIndex(id, out var antag) && antag.SetPreference)
                .ToList();

            var traits = TraitPreferences
                         .Where(prototypeManager.HasIndex)
                         .ToList();

            Name = name;
            var speciesName = CustomSpeciesName?.Trim() ?? string.Empty;
            CustomSpeciesName = new string(speciesName.Where(character => !char.IsControl(character)).Take(MaxNameLength).ToArray()).TrimEnd();
            FlavorText = flavortext;
            OocFlavorText = oocFlavorText;
            CharacterFlavorText = characterFlavorText;
            GreenFlavorText = greenFlavorText;
            YellowFlavorText = yellowFlavorText;
            RedFlavorText = redFlavorText;
            TagsFlavorText = tagsFlavorText;
            LinksFlavorText = linksFlavorText;
            Age = age;
            Sex = sex;
            Gender = gender;
            BankBalance = bankBalance;
            Appearance = appearance;
            SpawnPriority = spawnPriority;
            Voice = voice;
            BarkVoice = barkVoice;
            Wh40kBuild = Wh40kBuild.Validated();
            SpeechStyle = SpeechStyle.Validated();
            EnsureMarkingGlowValid();

            // Check if the company exists, if not set to "None"
            if (!string.IsNullOrEmpty(Company) &&
                Company != "None" &&
                !prototypeManager.HasIndex<CompanyPrototype>(Company))
            {
                Company = "None";
            }

            _jobPriorities.Clear();

            foreach (var (job, priority) in priorities)
            {
                _jobPriorities.Add(job, priority);
            }

            PreferenceUnavailable = prefsUnavailableMode;

            _antagPreferences.Clear();
            _antagPreferences.UnionWith(antags);

            _traitPreferences.Clear();
            _traitPreferences.UnionWith(GetValidTraits(traits, prototypeManager));

            // Checks prototypes exist for all loadouts and dump / set to default if not.
            var toRemove = new ValueList<string>();

            foreach (var (roleName, loadouts) in _loadouts)
            {
                if (loadouts.Role != roleName || !prototypeManager.HasIndex<RoleLoadoutPrototype>(roleName)) // Mono
                {
                    toRemove.Add(roleName);
                    continue;
                }

                loadouts.EnsureValid(this, session, collection);
            }

            foreach (var value in toRemove)
            {
                _loadouts.Remove(value);
            }
        }

        /// <summary>
        /// Takes in an IEnumerable of traits and returns a List of the valid traits.
        /// </summary>
        public List<ProtoId<TraitPrototype>> GetValidTraits(IEnumerable<ProtoId<TraitPrototype>> traits, IPrototypeManager protoManager)
        {
            // Track points count for each group.
            var groups = new Dictionary<string, int>();
            var result = new List<ProtoId<TraitPrototype>>();

            foreach (var trait in traits)
            {
                if (!protoManager.TryIndex(trait, out var traitProto))
                    continue;

                // Always valid.
                if (traitProto.Category == null)
                {
                    result.Add(trait);
                    continue;
                }

                // No category so dump it.
                if (!protoManager.TryIndex(traitProto.Category, out var category))
                    continue;

                var existing = groups.GetOrNew(category.ID);
                existing += traitProto.Cost;

                // Too expensive.
                if (existing > category.MaxTraitPoints)
                    continue;

                groups[category.ID] = existing;
                result.Add(trait);
            }

            return result;
        }

        public static bool CanHaveVoice(TTSVoicePrototype voice, Sex sex)
        {
            return voice.RoundStart && (voice.Sex == sex || voice.Sex == Sex.Unsexed);
        }

        public ICharacterProfile Validated(ICommonSession session, IDependencyCollection collection)
        {
            var profile = new HumanoidCharacterProfile(this);
            profile.EnsureValid(session, collection);
            return profile;
        }

        // sorry this is kind of weird and duplicated,
        /// working inside these non entity systems is a bit wack
        public static string GetName(string species, Gender gender)
        {
            var namingSystem = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<NamingSystem>();
            return namingSystem.GetName(species, gender);
        }

        public override bool Equals(object? obj)
        {
            return ReferenceEquals(this, obj) || obj is HumanoidCharacterProfile other && MemberwiseEquals(other);
        }

        public override int GetHashCode()
        {
            var hashCode = new HashCode();
            hashCode.Add(_jobPriorities);
            hashCode.Add(_antagPreferences);
            hashCode.Add(_traitPreferences);
            hashCode.Add(_loadouts);
            hashCode.Add(Name);
            hashCode.Add(FlavorText);
            hashCode.Add(OocFlavorText);
            hashCode.Add(CharacterFlavorText);
            hashCode.Add(GreenFlavorText);
            hashCode.Add(YellowFlavorText);
            hashCode.Add(RedFlavorText);
            hashCode.Add(TagsFlavorText);
            hashCode.Add(LinksFlavorText);
            hashCode.Add(ShareOocFlavorText);
            hashCode.Add(ShareLinksFlavorText);
            hashCode.Add(SharePreferencesFlavorText);
            hashCode.Add(Species);
            hashCode.Add(CustomSpeciesName);
            hashCode.Add(Age);
            hashCode.Add((int)Sex);
            hashCode.Add((int)Gender);
            hashCode.Add(Voice);
            hashCode.Add(BarkVoice);
            hashCode.Add(SpeechStyle);
            foreach (var glow in MarkingGlow)
                hashCode.Add(glow);
            hashCode.Add(Appearance);
            hashCode.Add(BankBalance); // Frontier
            // Mono start
            foreach (var flag in Flags)
                hashCode.Add(flag);
            foreach (var component in Components)
                hashCode.Add(component);
            foreach (var item in Items)
                hashCode.Add(item);
            // Mono end
            hashCode.Add((int)SpawnPriority);
            hashCode.Add((int)PreferenceUnavailable);
            hashCode.Add(Wh40kBuild);
            return hashCode.ToHashCode();
        }

        private static string SanitizeAndTruncate(string value, int maxLength)
        {
            var sanitized = FormattedMessage.RemoveMarkupOrThrow(value);
            return sanitized[..Math.Min(sanitized.Length, Math.Max(0, maxLength))];
        }

        private static string SanitizeMarkupAndTruncate(string value, int maxLength)
        {
            var length = Math.Min(value.Length, Math.Max(0, maxLength));
            return Wh40kDescriptionMarkup.SanitizeBasic(value[..length]);
        }

        private static string FormatTags(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var tags = input.Split(new[] { ',', ' ', '\n', '\r', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(tag => tag.Trim())
                .Where(tag => tag.Length > 0)
                .Select(tag => tag.StartsWith('#') ? tag : $"#{tag}")
                .Where(tag => tag.Length > 1);

            return string.Join(", ", tags);
        }

        public void SetLoadout(RoleLoadout loadout)
        {
            _loadouts[loadout.Role.Id] = loadout;
        }

        public HumanoidCharacterProfile WithLoadout(RoleLoadout loadout)
        {
            // Deep copies so we don't modify the DB profile.
            var copied = new Dictionary<string, RoleLoadout>();

            foreach (var proto in _loadouts)
            {
                if (proto.Key == loadout.Role)
                    continue;

                copied[proto.Key] = proto.Value.Clone();
            }

            copied[loadout.Role] = loadout.Clone();
            var profile = Clone();
            profile._loadouts = copied;
            return profile;
        }

        public RoleLoadout GetLoadoutOrDefault(string id, ICommonSession? session, ProtoId<SpeciesPrototype>? species, IEntityManager entManager, IPrototypeManager protoManager)
        {
            if (!_loadouts.TryGetValue(id, out var loadout))
            {
                loadout = new RoleLoadout(id);
                loadout.SetDefault(this, session, protoManager, force: true);
            }

            loadout.SetDefault(this, session, protoManager);
            return loadout;
        }

        public HumanoidCharacterProfile Clone()
        {
            return new HumanoidCharacterProfile(this);
        }
    }
}
