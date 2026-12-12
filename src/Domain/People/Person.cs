using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.People;

// a person can exist without a user
// the version also covers the person's email addresses and phone numbers (IPersonDetail), which can only be saved together with a change to the person
public class Person : SoftDeletableEntity, IStaticEntityType, IVersioned
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.Person;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public string? DisplayName { get; set; }
    public ValueSource DisplayNameSource { get; set; }
    public string? GivenName { get; set; }
    public ValueSource GivenNameSource { get; set; }
    public string? FamilyName { get; set; }
    public ValueSource FamilyNameSource { get; set; }
    public string? Locale { get; set; }
    public ValueSource LocaleSource { get; set; }
    public string? TimeZone { get; set; }
    public ValueSource TimeZoneSource { get; set; }
    public Guid Version { get; set; }

    public const int MaxLengthDisplayName = 200;
    public const int MaxLengthGivenName = 100;
    public const int MaxLengthFamilyName = 100;
    public const int MaxLengthLocale = 35; // RFC 5646 4.4.1
    public const int MaxLengthTimeZone = 64;
    public const int MaxEmailAddresses = 10;
    public const int MaxPhoneNumbers = 10;

    // characters that can make a value look like something else or like nothing (spoofing): control characters, the soft hyphen, the Arabic letter mark, the Hangul fillers,
    // the Mongolian vowel separator, the zero-width space, the direction marks, the line and paragraph separators, the bidi embeddings and overrides, the word joiner,
    // the invisible operators and bidi isolates, the byte order mark, the combining grapheme joiner, the Khmer inherent vowels, the Braille blank and the interlinear annotation characters
    // (blank or invisible characters that would let a name consist of nothing visible)
    // written only as regex escapes (verbatim string), never as the characters themselves, so that the .NET and the JavaScript engine (without the "u" flag) read the same characters
    // the zero-width non-joiner and joiner (U+200C, U+200D) are deliberately allowed: Persian, Kurdish and Indic names and emoji sequences need them
    // known limit: tag characters (U+E0000-U+E007F) are outside the BMP and can't be put in a class that both engines read the same way without the "u" flag
    public const string ExcludedCharacters = @"\x00-\x1F\x7F-\x9F\u00AD\u034F\u061C\u115F\u1160\u17B4\u17B5\u180E\u200B\u200E\u200F\u2028-\u202E\u2060-\u206F\u2800\u3164\uFEFF\uFFA0\uFFF9-\uFFFB";
    // allowed inside a name, but not enough to make one: the zero-width non-joiner and joiner and the variation selectors (U+FE00-U+FE0F, which end many emoji such as U+2764 U+FE0F)
    public const string JoinersAndSelectors = @"\u200C\u200D\uFE00-\uFE0F";
    // no leading or trailing whitespace, no excluded character, and at least one character that is neither whitespace, a joiner nor a variation selector (the lookahead scans a run of characters that are all in the class, then needs one that is not: no backtracking)
    // the optional group starts and ends with a character class and its middle is a single quantifier, so there is only one way to match the same text and invalid names are rejected in linear time
    // "$" alone would allow a newline at the end; "\z" would not, but is not supported by JavaScript (the pattern is included in the OpenAPI document)
    public const string RegexName = $@"^(?=[\s{JoinersAndSelectors}]*[^\s{JoinersAndSelectors}])[^\s{ExcludedCharacters}]([^{ExcludedCharacters}]*[^\s{ExcludedCharacters}])?$(?!\n)";
    // the shape of a BCP 47 language tag; no backtracking problem since every group starts with a mandatory "-"
    public const string RegexLocale = @"^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$(?!\n)";
    // the shape of an IANA time zone id; no backtracking problem since every group starts with a mandatory "/"
    public const string RegexTimeZone = @"^[A-Za-z0-9_+-]+(/[A-Za-z0-9_+-]+)*$(?!\n)";
}
