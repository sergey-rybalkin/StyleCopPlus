using System.Collections.Immutable;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using StyleCopPlus.Analyzers;
using StyleCopPlus.Test.Helpers;
using TestHelper;

namespace StyleCopPlus.Test.Analyzers
{
    [TestClass]
    public class SP2100AnalyzerTests : DiagnosticVerifier
    {
        [TestMethod]
        [DataRow(null, "100", 100, 1)]
        [DataRow("{}", "100", 100, 1)]
        [DataRow("{\"maxLineLength\": \"invalid\", \"maxFileLength\": 400}", "100", 100, 1)]
        [DataRow("{\"maxLineLength\": 110}", "100", 110, 2)]
        [DataRow("{\"maxLineLength\": 90}", "100", 90, 2)]
        [DataRow(null, null, 110, 1)]
        [DataRow(null, "unset", 110, 1)]
        [DataRow(null, "0", 110, 1)]
        [DataRow(null, "invalid", 110, 1)]
        public async Task UsesConfiguredLimitForEachFile(
            string styleCopJson, string editorConfigLimit, int expectedLimit, int expectedDiagnosticCount)
        {
            const int LineLength = 120;
            string source = "//" + new string('a', LineLength - 2);
            SyntaxTree firstTree = CSharpSyntaxTree.ParseText(source, path: "First.cs");
            SyntaxTree secondTree = CSharpSyntaxTree.ParseText(source, path: "Second.cs");
            var compilation = CSharpCompilation.Create("Test", new[] { firstTree, secondTree });

            var provider = Substitute.For<AnalyzerConfigOptionsProvider>();
            var firstOptions = Substitute.For<AnalyzerConfigOptions>();
            if (editorConfigLimit != null)
                firstOptions.TryGetValue("max_line_length", out Arg.Any<string>()).Returns(call => {
                    call[1] = editorConfigLimit;
                    return true;
                });
            provider.GetOptions(firstTree).Returns(firstOptions);

            var secondOptions = Substitute.For<AnalyzerConfigOptions>();
            secondOptions.TryGetValue("max_line_length", out Arg.Any<string>()).Returns(call => {
                call[1] = LineLength.ToString();
                return true;
            });
            provider.GetOptions(secondTree).Returns(secondOptions);

            var additionalFiles = ImmutableArray<AdditionalText>.Empty;
            if (styleCopJson != null)
            {
                var settingsFile = Substitute.For<AdditionalText>();
                settingsFile.Path.Returns("stylecop.json");
                settingsFile.GetText().Returns(SourceText.From(styleCopJson));
                additionalFiles = additionalFiles.Add(settingsFile);
            }

            var options = new AnalyzerOptions(additionalFiles, provider);
            var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(GetCSharpDiagnosticAnalyzer());
            var diagnostics = await compilation.WithAnalyzers(analyzers, options).GetAnalyzerDiagnosticsAsync();

            Assert.HasCount(expectedDiagnosticCount, diagnostics);
            foreach (Diagnostic diagnostic in diagnostics)
            {
                Assert.AreEqual(SP2100LineTooLongAnalyzer.DiagnosticId, diagnostic.Id);
                Assert.AreEqual(
                    string.Format(SP2100LineTooLongAnalyzer.MessageFormat, expectedLimit, LineLength),
                    diagnostic.GetMessage());
            }

            if (expectedDiagnosticCount == 1)
                Assert.AreSame(firstTree, diagnostics[0].Location.SourceTree);
        }

        [TestMethod]
        public void DoesNotReport_EmptyString()
        {
            var test = string.Empty;

            VerifyCSharpDiagnostic(test);
        }

        [TestMethod]
        public void Reports_LongConstructorDefinition()
        {
            string test = DataHelper.GetEmbeddedResource(DataHelper.SP2100ConstructorDefinition);
            DiagnosticResult expected = CreateResult(132, 5);

            VerifyCSharpDiagnostic(test, expected);
        }

        [TestMethod]
        public void Reports_LongConstructorInvocation()
        {
            string test = DataHelper.GetEmbeddedResource(DataHelper.SP2100ConstructorInvocation);
            DiagnosticResult expected = CreateResult(173, 17);

            VerifyCSharpDiagnostic(test, expected);
        }

        [TestMethod]
        public void Reports_LongMethodDefinition()
        {
            string test = DataHelper.GetEmbeddedResource(DataHelper.SP2100MethodDefinition);
            DiagnosticResult expected = CreateResult(129, 16);

            VerifyCSharpDiagnostic(test, expected);
        }

        [TestMethod]
        public void Reports_LongMethodInvocation()
        {
            string test = DataHelper.GetEmbeddedResource(DataHelper.SP2100MethodInvocation);
            DiagnosticResult expected = CreateResult(121, 16);

            VerifyCSharpDiagnostic(test, expected);
        }

        [TestMethod]
        public void Reports_LongMethodInvocationWithAssignment()
        {
            string test = DataHelper.GetEmbeddedResource(DataHelper.SP2100MethodInvocationWithAssignment);
            DiagnosticResult expected = CreateResult(134, 16);

            VerifyCSharpDiagnostic(test, expected);
        }

        [TestMethod]
        public void Reports_LongFluentApiCalls()
        {
            string test = DataHelper.GetEmbeddedResource(DataHelper.SP2100FluentApi);
            DiagnosticResult expected = CreateResult(182, 36);

            VerifyCSharpDiagnostic(test, expected);
        }

        protected override DiagnosticAnalyzer GetCSharpDiagnosticAnalyzer()
        {
            return new SP2100LineTooLongAnalyzer();
        }

        private DiagnosticResult CreateResult(int exceededLineLength, int lineNumber)
        {
            return new DiagnosticResult
            {
                Id = SP2100LineTooLongAnalyzer.DiagnosticId,
                Message = string.Format(
                    SP2100LineTooLongAnalyzer.MessageFormat,
                    Settings.SP2100MaxLineLengthDefault,
                    exceededLineLength),
                Severity = DiagnosticSeverity.Warning,
                Locations = new[]
                {
                     new DiagnosticResultLocation(
                         "Test0.cs",
                         lineNumber,
                         Settings.SP2100MaxLineLengthDefault + 1)
                }
            };
        }
    }
}
