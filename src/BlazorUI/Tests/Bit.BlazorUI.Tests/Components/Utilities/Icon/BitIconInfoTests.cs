using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Utilities.Icon;

[TestClass]
public class BitIconInfoTests
{
    [TestMethod]
    public void ConstructorShouldSetAllProperties()
    {
        var iconInfo = new BitIconInfo("home", "fa", "fa-");

        Assert.AreEqual("home", iconInfo.Name);
        Assert.AreEqual("fa", iconInfo.BaseClass);
        Assert.AreEqual("fa-", iconInfo.Prefix);
    }

    [TestMethod]
    public void ConstructorWithOnlyNameShouldSetNameOnly()
    {
        var iconInfo = new BitIconInfo("home");

        Assert.AreEqual("home", iconInfo.Name);
        Assert.IsNull(iconInfo.BaseClass);
        Assert.IsNull(iconInfo.Prefix);
    }

    [TestMethod]
    public void GetCssClassesWithBaseClassAndPrefixShouldReturnCorrectClasses()
    {
        var iconInfo = new BitIconInfo("home", "fa", "fa-");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("fa fa-home", result);
    }

    [TestMethod]
    public void GetCssClassesWithBaseClassOnlyShouldReturnBaseClassAndName()
    {
        var iconInfo = new BitIconInfo("home", "material-icons", "");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("material-icons home", result);
    }

    [TestMethod]
    public void GetCssClassesWithPrefixOnlyShouldReturnPrefixedName()
    {
        var iconInfo = new BitIconInfo("home", "", "icon-");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("icon-home", result);
    }

    [TestMethod]
    public void GetCssClassesWithEmptyBaseClassAndPrefixShouldReturnNameOnly()
    {
        var iconInfo = new BitIconInfo("home", "", "");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("home", result);
    }

    // Factory Method Tests

    [TestMethod]
    public void CssShouldCreateIconInfoWithEmptyBaseClassAndPrefix()
    {
        var iconInfo = BitIconInfo.Css("fa-solid fa-home");

        Assert.AreEqual("fa-solid fa-home", iconInfo.Name);
        Assert.AreEqual("", iconInfo.BaseClass);
        Assert.AreEqual("", iconInfo.Prefix);
        Assert.AreEqual("fa-solid fa-home", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void FontAwesomeShouldCreateIconInfoForFontAwesome6()
    {
        var iconInfo = BitIconInfo.Fa("fa-solid fa-home");

        Assert.AreEqual("fa-solid fa-home", iconInfo.Name);
        Assert.AreEqual("", iconInfo.BaseClass);
        Assert.AreEqual("", iconInfo.Prefix);
        Assert.AreEqual("fa-solid fa-home", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void FontAwesomeShouldHandleBrandIcons()
    {
        var iconInfo = BitIconInfo.Fa("fa-brands fa-github");

        Assert.AreEqual("fa-brands fa-github", iconInfo.Name);
        Assert.AreEqual("fa-brands fa-github", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void BootstrapShouldCreateBootstrapIconInfo()
    {
        var iconInfo = BitIconInfo.Bi("check-circle");

        Assert.AreEqual("check-circle", iconInfo.Name);
        Assert.AreEqual("bi", iconInfo.BaseClass);
        Assert.AreEqual("bi-", iconInfo.Prefix);
        Assert.AreEqual("bi bi-check-circle", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void BootstrapShouldHandleVariousIconNames()
    {
        var iconInfo = BitIconInfo.Bi("house");

        Assert.AreEqual("house", iconInfo.Name);
        Assert.AreEqual("bi", iconInfo.BaseClass);
        Assert.AreEqual("bi-", iconInfo.Prefix);
        Assert.AreEqual("bi bi-house", iconInfo.GetCssClasses());
    }

    // Implicit Conversion Tests

    [TestMethod]
    public void ImplicitConversionFromStringShouldCreateIconInfo()
    {
        BitIconInfo iconInfo = "home";

        Assert.AreEqual("home", iconInfo.Name);
        Assert.IsNull(iconInfo.BaseClass);
        Assert.IsNull(iconInfo.Prefix);
    }

    [TestMethod]
    public void ImplicitConversionFromNullStringShouldReturnNull()
    {
        string? nullString = null;
        BitIconInfo? iconInfo = nullString;

        Assert.IsNull(iconInfo);
    }

    [TestMethod]
    public void ImplicitConversionToStringShouldReturnName()
    {
        var iconInfo = new BitIconInfo("home", "fa", "fa-");

        string? result = iconInfo;

        Assert.AreEqual("home", result);
    }

    [TestMethod]
    public void ImplicitConversionFromNullIconInfoShouldReturnNull()
    {
        BitIconInfo? iconInfo = null;

        string? result = iconInfo;

        Assert.IsNull(result);
    }

    // CSS class generation tests

    [TestMethod]
    public void GetCssClassesFontAwesome6SolidIconShouldGenerateCorrectClasses()
    {
        var iconInfo = BitIconInfo.Fa("fa-solid fa-user");

        Assert.AreEqual("fa-solid fa-user", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void GetCssClassesFontAwesome6RegularIconShouldGenerateCorrectClasses()
    {
        var iconInfo = BitIconInfo.Fa("fa-regular fa-heart");

        Assert.AreEqual("fa-regular fa-heart", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void GetCssClassesFontAwesome6BrandIconShouldGenerateCorrectClasses()
    {
        var iconInfo = BitIconInfo.Fa("fa-brands fa-github");

        Assert.AreEqual("fa-brands fa-github", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void GetCssClassesBootstrapShouldGenerateCorrectClasses()
    {
        var iconInfo = BitIconInfo.Bi("arrow-right");

        Assert.AreEqual("bi bi-arrow-right", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void GetCssClassesCustomCssShouldGenerateCorrectClasses()
    {
        var iconInfo = BitIconInfo.Css("my-custom-icon-class");

        Assert.AreEqual("my-custom-icon-class", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void GetCssClassesCustomIconWithConstructorShouldGenerateCorrectClasses()
    {
        var iconInfo = new BitIconInfo("custom-icon", "my-icons", "ico-");

        Assert.AreEqual("my-icons ico-custom-icon", iconInfo.GetCssClasses());
    }

    // Edge Cases

    [TestMethod]
    public void GetCssClassesWithEmptyBaseClassShouldHandleCorrectly()
    {
        var iconInfo = new BitIconInfo("home", "", "icon-");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("icon-home", result);
    }

    [TestMethod]
    public void GetCssClassesWithEmptyPrefixShouldHandleCorrectly()
    {
        var iconInfo = new BitIconInfo("home", "icons", "");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("icons home", result);
    }

    [TestMethod]
    public void GetCssClassesWithAllEmptyStringsShouldReturnEmptyString()
    {
        var iconInfo = new BitIconInfo("", "", "");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("", result);
    }

    [TestMethod]
    public void GetCssClassesWithSpecialCharactersInNameShouldHandleCorrectly()
    {
        var iconInfo = BitIconInfo.Fa("fa-solid fa-arrow-circle-right");

        Assert.AreEqual("fa-solid fa-arrow-circle-right", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void GetCssClassesBootstrapWithHyphenatedNameShouldHandleCorrectly()
    {
        var iconInfo = BitIconInfo.Bi("check-circle-fill");

        Assert.AreEqual("bi bi-check-circle-fill", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void DefaultConstructorShouldCreateEmptyIconInfo()
    {
        var iconInfo = new BitIconInfo();

        Assert.IsNull(iconInfo.Name);
        Assert.IsNull(iconInfo.BaseClass);
        Assert.IsNull(iconInfo.Prefix);
    }

    [TestMethod]
    public void GetCssClassesWithNullNameShouldReturnEmptyString()
    {
        var iconInfo = new BitIconInfo();

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("", result);
    }

    // Bit Factory Method Tests

    [TestMethod]
    public void BitShouldCreateIconInfoForBitBlazorUIIcons()
    {
        var iconInfo = BitIconInfo.Bit("Add");

        Assert.AreEqual("Add", iconInfo.Name);
        Assert.AreEqual("bit-icon", iconInfo.BaseClass);
        Assert.AreEqual("bit-icon--", iconInfo.Prefix);
        Assert.AreEqual("bit-icon bit-icon--Add", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void BitShouldHandleVariousIconNames()
    {
        var iconInfo = BitIconInfo.Bit("ChevronDown");

        Assert.AreEqual("ChevronDown", iconInfo.Name);
        Assert.AreEqual("bit-icon", iconInfo.BaseClass);
        Assert.AreEqual("bit-icon--", iconInfo.Prefix);
        Assert.AreEqual("bit-icon bit-icon--ChevronDown", iconInfo.GetCssClasses());
    }

    // From Method Tests

    [TestMethod]
    public void FromShouldReturnIconWhenIconIsProvided()
    {
        var icon = BitIconInfo.Fa("fa-solid fa-home");

        var result = BitIconInfo.From(icon, "Add");

        Assert.AreSame(icon, result);
    }

    [TestMethod]
    public void FromShouldCreateBitIconWhenOnlyIconNameIsProvided()
    {
        var result = BitIconInfo.From(null, "Add");

        Assert.IsNotNull(result);
        Assert.AreEqual("Add", result.Name);
        Assert.AreEqual("bit-icon", result.BaseClass);
        Assert.AreEqual("bit-icon--", result.Prefix);
        Assert.AreEqual("bit-icon bit-icon--Add", result.GetCssClasses());
    }

    [TestMethod]
    public void FromShouldReturnNullWhenBothParametersAreNull()
    {
        var result = BitIconInfo.From(null, null);

        Assert.IsNull(result);
    }

    [TestMethod]
    public void FromShouldReturnNullWhenIconNameIsEmpty()
    {
        var result = BitIconInfo.From(null, "");

        Assert.IsNull(result);
    }

    [TestMethod]
    public void FromShouldPrioritizeIconOverIconName()
    {
        var icon = BitIconInfo.Bi("house");

        var result = BitIconInfo.From(icon, "Add");

        Assert.AreSame(icon, result);
        Assert.AreEqual("bi bi-house", result?.GetCssClasses());
    }

    // Null BaseClass and Prefix Tests

    [TestMethod]
    public void GetCssClassesWithNullBaseClassAndNullPrefixShouldReturnNameOnly()
    {
        var iconInfo = new BitIconInfo("home");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("home", result);
    }

    [TestMethod]
    public void GetCssClassesWithNullBaseClassAndPrefixShouldReturnPrefixedName()
    {
        var iconInfo = new BitIconInfo("home", null, "icon-");

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("icon-home", result);
    }

    [TestMethod]
    public void GetCssClassesWithBaseClassAndNullPrefixShouldReturnBaseClassAndName()
    {
        var iconInfo = new BitIconInfo("home", "material-icons", null);

        var result = iconInfo.GetCssClasses();

        Assert.AreEqual("material-icons home", result);
    }

    // FontAwesome Shorthand Tests

    [TestMethod]
    public void FontAwesomeShouldAddFaPrefixWhenMissing()
    {
        var iconInfo = BitIconInfo.Fa("solid home");

        Assert.AreEqual("fa-solid fa-home", iconInfo.Name);
        Assert.AreEqual("fa-solid fa-home", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void FontAwesomeShouldNotAddFaPrefixWhenAlreadyPresent()
    {
        var iconInfo = BitIconInfo.Fa("fa-solid fa-home");

        Assert.AreEqual("fa-solid fa-home", iconInfo.Name);
        Assert.AreEqual("fa-solid fa-home", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void FontAwesomeShouldHandleMixedPrefixes()
    {
        var iconInfo = BitIconInfo.Fa("fa-solid home");

        Assert.AreEqual("fa-solid fa-home", iconInfo.Name);
        Assert.AreEqual("fa-solid fa-home", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void FontAwesomeShouldHandleExtraSpaces()
    {
        var iconInfo = BitIconInfo.Fa("  solid   home  ");

        Assert.AreEqual("fa-solid fa-home", iconInfo.Name);
        Assert.AreEqual("fa-solid fa-home", iconInfo.GetCssClasses());
    }

    // Material Icons / Material Symbols (ligature-based sets)

    [TestMethod]
    public void MiShouldPutTheLigatureOnContentAndTheFamilyOnTheClass()
    {
        var iconInfo = BitIconInfo.Mi("home");

        Assert.AreEqual("home", iconInfo.Content);
        Assert.AreEqual("material-icons", iconInfo.BaseClass);
        Assert.IsNull(iconInfo.Name);
        Assert.AreEqual("material-icons", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void MiShouldRespectTheStyle()
    {
        var iconInfo = BitIconInfo.Mi("home", "outlined");

        Assert.AreEqual("home", iconInfo.Content);
        Assert.AreEqual("material-icons-outlined", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void MsShouldDefaultToTheOutlinedStyle()
    {
        var iconInfo = BitIconInfo.Ms("home");

        Assert.AreEqual("home", iconInfo.Content);
        Assert.AreEqual("material-symbols-outlined", iconInfo.GetCssClasses());
    }

    [TestMethod,
        DataRow("outlined", "material-symbols-outlined"),
        DataRow("rounded", "material-symbols-rounded"),
        DataRow("sharp", "material-symbols-sharp")
    ]
    public void MsShouldRespectTheStyle(string style, string expected)
    {
        var iconInfo = BitIconInfo.Ms("home", style);

        Assert.AreEqual(expected, iconInfo.GetCssClasses());
    }

    // IsEmpty

    [TestMethod]
    public void IsEmptyShouldBeTrueForAnInstanceThatNamesNothing()
    {
        Assert.IsTrue(new BitIconInfo().IsEmpty);
        Assert.IsTrue(new BitIconInfo("").IsEmpty);
        Assert.IsTrue(new BitIconInfo("", "", "").IsEmpty);
    }

    [TestMethod]
    public void IsEmptyShouldBeFalseWhenAnythingNamesAGlyph()
    {
        Assert.IsFalse(new BitIconInfo("home").IsEmpty);
        Assert.IsFalse(BitIconInfo.Bit("Add").IsEmpty);
        Assert.IsFalse(BitIconInfo.Ms("home").IsEmpty);
        Assert.IsFalse(new BitIconInfo { Content = "home" }.IsEmpty);
    }

    [TestMethod]
    public void FromShouldFallBackToIconNameWhenTheIconNamesNothing()
    {
        var result = BitIconInfo.From(new BitIconInfo(), "Add");

        Assert.IsNotNull(result);
        Assert.AreEqual("bit-icon bit-icon--Add", result.GetCssClasses());
    }

    // Equality

    [TestMethod]
    public void TwoDescriptionsOfTheSameGlyphShouldBeEqual()
    {
        Assert.AreEqual(BitIconInfo.Bit("Add"), BitIconInfo.Bit("Add"));
        Assert.AreEqual(BitIconInfo.Fa("solid house"), BitIconInfo.Fa("fa-solid fa-house"));
        Assert.AreEqual(BitIconInfo.Ms("home"), BitIconInfo.Ms("home"));
        Assert.AreEqual(BitIconInfo.Bit("Add").GetHashCode(), BitIconInfo.Bit("Add").GetHashCode());
    }

    [TestMethod]
    public void TwoDescriptionsOfDifferentGlyphsShouldNotBeEqual()
    {
        Assert.AreNotEqual(BitIconInfo.Bit("Add"), BitIconInfo.Bit("Remove"));
        Assert.AreNotEqual(BitIconInfo.Bit("Add"), BitIconInfo.Bi("add"));
        Assert.AreNotEqual(BitIconInfo.Ms("home"), BitIconInfo.Ms("house"));
        Assert.AreNotEqual<BitIconInfo?>(null, BitIconInfo.Bit("Add"));
    }

    [TestMethod]
    public void EqualityShouldSeeThroughTheImplicitConversionFromString()
    {
        BitIconInfo a = "fa-solid fa-house";
        BitIconInfo b = "fa-solid fa-house";

        Assert.AreEqual(a, b);
    }

    [TestMethod]
    public void ToStringShouldReturnTheCssClasses()
    {
        Assert.AreEqual("bit-icon bit-icon--Add", BitIconInfo.Bit("Add").ToString());
        Assert.AreEqual("bi bi-house", BitIconInfo.Bi("house").ToString());
    }

    // A base class with no name behind it still has a class to give: that is what a ligature set is.

    [TestMethod]
    public void GetCssClassesWithOnlyABaseClassShouldReturnThatBaseClass()
    {
        var iconInfo = new BitIconInfo { BaseClass = "material-icons" };

        Assert.AreEqual("material-icons", iconInfo.GetCssClasses());
    }

    [TestMethod]
    public void EqualityShouldTellTwoLigaturesOfOneFamilyApart()
    {
        // Same classes, different glyph: the ligature is the only thing naming it.
        Assert.AreNotEqual(BitIconInfo.Ms("home"), BitIconInfo.Ms("search"));
        Assert.AreNotEqual(BitIconInfo.Ms("home").GetHashCode(), BitIconInfo.Ms("search").GetHashCode());
    }

    [TestMethod]
    public void EqualityShouldBeFalseForSomethingThatIsNotAnIcon()
    {
        Assert.IsFalse(BitIconInfo.Bit("Add").Equals("bit-icon bit-icon--Add"));
        Assert.IsFalse(BitIconInfo.Bit("Add").Equals((object?)null));
    }

    [TestMethod]
    public void EqualityShouldBeTrueForTheSameInstance()
    {
        var icon = BitIconInfo.Bit("Add");

        Assert.IsTrue(icon.Equals(icon));
    }

    [TestMethod]
    public void MsShouldFallBackToTheOutlinedStyleForAnEmptyStyle()
    {
        Assert.AreEqual("material-symbols-outlined", BitIconInfo.Ms("home", "").GetCssClasses());
    }

    [TestMethod]
    public void MiShouldFallBackToTheFilledFamilyForAnEmptyStyle()
    {
        Assert.AreEqual("material-icons", BitIconInfo.Mi("home", "").GetCssClasses());
    }

    [TestMethod]
    public void FaShouldNameNoGlyphForAnEmptyList()
    {
        Assert.IsTrue(BitIconInfo.Fa("").IsEmpty);
        Assert.IsTrue(BitIconInfo.Fa("   ").IsEmpty);
    }

    [TestMethod]
    public void FromShouldReturnTheEmptyIconWhenThereIsNoNameToFallBackTo()
    {
        var empty = new BitIconInfo();

        // Nothing names a glyph, so nothing is invented: the instance the caller passed comes back and
        // the component draws no glyph at all.
        Assert.AreSame(empty, BitIconInfo.From(empty, null));
        Assert.AreSame(empty, BitIconInfo.From(empty, ""));
    }

    // The internal GetCss, which the components of the package call (the tests see the public API alone).
    private static string? GetCss(BitIconInfo? icon, string? name) =>
        (string?)typeof(BitIconInfo).GetMethod("GetCss", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, [icon, name]);

    // F5.1: the classes a component draws for an icon given as an instance or a name are read without an instance for a
    // built-in name, and are what From(icon, name)?.GetCssClasses() gives in every case.
    [TestMethod]
    [DataRow(null, null)]
    [DataRow(null, "")]
    [DataRow(null, "Add")]
    [DataRow(null, "ChevronRight bit-ico-r90")]
    [DataRow("fa-solid fa-house", null)]
    [DataRow("fa-solid fa-house", "Add")]
    [DataRow("", "Add")]
    [DataRow("", null)]
    public void GetCssShouldGiveWhatFromGives(string? css, string? name)
    {
        var icon = css is null ? null : BitIconInfo.Css(css);

        Assert.AreEqual(BitIconInfo.From(icon, name)?.GetCssClasses(), GetCss(icon, name));

        var ligature = BitIconInfo.Mi("home");
        Assert.AreEqual(BitIconInfo.From(ligature, name)?.GetCssClasses(), GetCss(ligature, name));
    }

    [TestMethod]
    public void GetCssShouldReadABuiltInNameOffItsTable()
    {
        Assert.AreSame(GetCss(null, "Accept"), GetCss(null, "Accept"));
        Assert.AreEqual("bit-icon bit-icon--Accept", GetCss(null, "Accept"));
    }

    // An instance keeps the classes it was asked for, and makes them again after a property they are made of is set.
    [TestMethod]
    public void GetCssClassesShouldFollowThePropertiesItIsMadeOf()
    {
        var icon = new BitIconInfo("house", "fa", "fa-");
        Assert.AreSame(icon.GetCssClasses(), icon.GetCssClasses());
        Assert.AreEqual("fa fa-house", icon.GetCssClasses());

        icon.Name = "gear";
        Assert.AreEqual("fa fa-gear", icon.GetCssClasses());

        icon.Prefix = "fa-solid fa-";
        Assert.AreEqual("fa fa-solid fa-gear", icon.GetCssClasses());

        icon.BaseClass = null;
        Assert.AreEqual("fa-solid fa-gear", icon.GetCssClasses());
    }
}
