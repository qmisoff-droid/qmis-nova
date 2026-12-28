using System.Collections;
using System.Globalization;
using System.Resources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Presentation;

namespace NovaOS.Tests;

[TestClass]
public sealed class LocalizationTests
{
    [TestMethod]
    public void RussianResourcesCoverEveryNeutralKeyWithoutFallback()
    {
        var resources = new ResourceManager("NovaOS.Presentation.Strings", typeof(MainViewModel).Assembly);
        var english = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false);
        var russian = resources.GetResourceSet(CultureInfo.GetCultureInfo("ru"), true, false);
        Assert.IsNotNull(english);
        Assert.IsNotNull(russian);

        foreach (DictionaryEntry item in english)
        {
            var key = (string)item.Key;
            var translation = russian.GetString(key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(translation), key);
            Assert.AreNotEqual(item.Value, translation, key);
        }
    }
}
