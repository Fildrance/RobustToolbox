using System.Collections.Immutable;
using System.Reflection.Metadata;
using Moq;
using NUnit.Framework;
using Pidgin;
using Robust.Shared.ContentPack;
using Robust.Shared.Log;
using static Robust.Shared.ContentPack.AssemblyTypeChecker;

namespace Robust.Shared.Tests.ContentPack
{
    [Parallelizable(ParallelScope.All)]
    [TestFixture]
    internal sealed class AssemblyTypeCheckerParsingTest
    {
        [Test]
        public void TestMethod()
        {
            var res = MethodParser.ParseOrThrow("  void foo ( int , string )");

            Assert.That(res.Name, Is.EqualTo("foo"));
            Assert.That(res.ReturnType, Is.EqualTo(new MTypePrimitive(PrimitiveTypeCode.Void)));
            Assert.That(res.ParameterTypes,
                Is.EquivalentTo(new[]
                {
                    new MTypePrimitive(PrimitiveTypeCode.Int32),
                    new MTypePrimitive(PrimitiveTypeCode.String)
                }));
        }

        [Test]
        public void TestParseConstructor()
        {
            var res = MethodParser.ParseOrThrow("  void .ctor ( int , string )");

            Assert.That(res.Name, Is.EqualTo(".ctor"));
            Assert.That(res.ReturnType, Is.EqualTo(new MTypePrimitive(PrimitiveTypeCode.Void)));
            Assert.That(res.ParameterTypes,
                Is.EquivalentTo(new[]
                {
                    new MTypePrimitive(PrimitiveTypeCode.Int32),
                    new MTypePrimitive(PrimitiveTypeCode.String)
                }));
        }

        [Test]
        public void TestMethodInvalid()
        {
            Assert.That(() => MethodParser.ParseOrThrow("foo ( int , string)"), Throws.InstanceOf<ParseException>());
        }

        [Test]
        public void TestField()
        {
            var res = FieldParser.ParseOrThrow("string bar");

            Assert.That(res.Name, Is.EqualTo("bar"));
            Assert.That(res.FieldType, Is.EqualTo(new MTypePrimitive(PrimitiveTypeCode.String)));
        }

        [Test]
        public void TestGenericMethod()
        {
            var res = MethodParser.ParseOrThrow("string Concat(System.Collections.Generic.IEnumerable`1<!!0>)");

            Assert.That(res.Name, Is.EqualTo("Concat"));
            Assert.That(res.ReturnType, Is.EqualTo(new MTypePrimitive(PrimitiveTypeCode.String)));
            Assert.That(res.ParameterTypes,
                Is.EquivalentTo(new MType[]
                {
                    new MTypeGeneric(
                        new MTypeParsed("System.Collections.Generic.IEnumerable`1"),
                        new MType[] {new MTypeGenericMethodPlaceHolder(0)}.ToImmutableArray())
                }));
        }

        [Test]
        public void RuntimeWhitelist_AllowsExactMethodAndFieldEntries()
        {
            var checker = new AssemblyTypeChecker(null!, new Mock<ISawmill>().Object);

            Assert.Multiple(() =>
            {
                Assert.That(checker.IsMemberAccessAllowed(typeof(string).GetProperty(nameof(string.Length))!.GetMethod!),
                    Is.True);
                Assert.That(checker.IsMemberAccessAllowed(typeof(string).GetField(nameof(string.Empty))!), Is.True);
            });
        }

        [Test]
        public void RuntimeWhitelist_DeniesMissingMemberEntry()
        {
            var checker = new AssemblyTypeChecker(null!, new Mock<ISawmill>().Object);
            var readLine = typeof(System.Console).GetMethod(nameof(System.Console.ReadLine))!;

            Assert.That(checker.IsMemberAccessAllowed(readLine), Is.False);
        }
    }
}
