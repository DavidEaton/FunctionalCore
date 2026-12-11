using System;
using System.Linq;
using System.Reflection;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

public class FoundationTests
{
    [Fact]
    public void LibraryReferencesNet11RuntimeContract()
    {
        var library = Assembly.Load("FunctionalCore");
        var runtime = library.GetReferencedAssemblies().Single(reference => reference.Name == "System.Runtime");

        runtime.Version.ShouldBe(new Version(11, 0, 0, 0));
    }
}
