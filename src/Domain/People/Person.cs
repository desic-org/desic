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
    // the tag characters and supplementary variation selectors (plane 14, U+E0000-U+E01EF) stay allowed, since some flag emoji end with them, but they don't count as visible (see TagCharacterUnits)
    public const string ExcludedCharacters = @"\x00-\x1F\x7F-\x9F\u00AD\u034F\u061C\u115F\u1160\u17B4\u17B5\u180E\u200B\u200E\u200F\u2028-\u202E\u2060-\u206F\u2800\u3164\uFEFF\uFFA0\uFFF0-\uFFFB";
    // allowed inside a name, but not enough to make one: the zero-width non-joiner and joiner and the variation selectors (U+FE00-U+FE0F, which end many emoji such as U+2764 U+FE0F, and the Mongolian ones U+180B-U+180D and U+180F)
    public const string JoinersAndSelectors = @"\u200C\u200D\u180B-\u180D\u180F\uFE00-\uFE0F";
    // the UTF-16 units of the characters of plane 14 (U+E0000-U+E0FFF): the high surrogates U+DB40-U+DB43 and the low surrogates; only used by the lookahead of RegexName, since the other characters outside the BMP start with another high surrogate, which counts as visible
    // (both engines match UTF-16 units without the "u" flag, so a name of only plane 14 characters is rejected, while a flag emoji ending with tag characters is not)
    // still not covered: the invisible format characters outside the BMP (U+1BCA0-U+1BCA3, U+1D173-U+1D17A), which count as visible here
    public const string TagCharacterUnits = @"\uDB40-\uDB43\uDC00-\uDFFF";
    // no leading or trailing whitespace, no excluded character, and at least one character that is neither whitespace, a joiner, a variation selector nor part of a plane 14 character (the lookahead scans a run of characters that are all in the class, then needs one that is not: no backtracking)
    // the optional group starts and ends with a character class and its middle is a single quantifier, so there is only one way to match the same text and invalid names are rejected in linear time
    // "$" alone would allow a newline at the end; "\z" would not, but is not supported by JavaScript (the pattern is included in the OpenAPI document)
    public const string RegexName = $@"^(?=[\s{JoinersAndSelectors}{TagCharacterUnits}]*[^\s{JoinersAndSelectors}{TagCharacterUnits}])[^\s{ExcludedCharacters}]([^{ExcludedCharacters}]*[^\s{ExcludedCharacters}])?$(?!\n)";
    // the shape of a BCP 47 language tag; no backtracking problem since every group starts with a mandatory "-"
    public const string RegexLocale = @"^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$(?!\n)";
    // the shape of an IANA time zone id; no backtracking problem since every group starts with a mandatory "/"
    public const string RegexTimeZone = @"^[A-Za-z0-9_+-]+(/[A-Za-z0-9_+-]+)*$(?!\n)";
}
