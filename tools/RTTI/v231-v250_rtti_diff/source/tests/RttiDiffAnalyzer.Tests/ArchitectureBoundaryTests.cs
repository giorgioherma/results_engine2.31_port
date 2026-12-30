using System.Reflection;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ArchitectureBoundaryTests
{
    [TestMethod]
    public void ApplicationAssemblyDoesNotReferencePresentationFrameworks()
    {
        var application = Assembly.Load("RttiDiffAnalyzer.Application");

        var references = application.GetReferencedAssemblies()
            .Select(value => value.Name)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "System.Windows.Forms");
        CollectionAssert.DoesNotContain(references, "PresentationFramework");
    }
}
