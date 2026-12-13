using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// Unity wait instructions are enumerators. The engine must poll them while the generation stream stays sealed.
/// </summary>
public class GenerationYieldTests
{
	[Fact]
	public void Classify_ACustomYieldInstruction_IsAWait_NotANestedCoroutine() =>
		Assert.Equal(GenerationYield.Kind.Wait, GenerationYield.Classify(isEnumerator: true, isWaitInstruction: true));

	[Fact]
	public void Classify_ANestedGenerationCoroutine_IsDrivenRecursively() =>
		Assert.Equal(GenerationYield.Kind.Nested, GenerationYield.Classify(isEnumerator: true, isWaitInstruction: false));

	[Fact]
	public void Classify_APlainYield_SealsOneSegment() =>
		Assert.Equal(GenerationYield.Kind.Plain, GenerationYield.Classify(isEnumerator: false, isWaitInstruction: false));

	[Fact]
	public void Classify_TheWaitFact_OutranksTheEnumeratorFact() =>
		// Unity's wait types are always enumerators, so this combination is unreachable in
		// production; the case pins the rule's precedence (wait first), not a real input.
		Assert.Equal(GenerationYield.Kind.Wait, GenerationYield.Classify(isEnumerator: false, isWaitInstruction: true));
}
