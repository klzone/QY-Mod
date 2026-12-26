using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleCountdownPointerPolicyTests
	{
		[Fact]
		public void CapsulePointer_IsAccepted_WhenNoExplicitModalIsOpen_EvenWithExtraRaycastHits()
		{
			Assert.False(CycleCountdownPointerPolicy.IsExplicitModalBlocked(false, false, false, false, false));
			Assert.True(CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(false));
			Assert.True(CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(false, true));
		}

		[Theory]
		[InlineData(true, false, false, false, false)]
		[InlineData(false, true, false, false, false)]
		[InlineData(false, false, true, false, false)]
		[InlineData(false, false, false, true, false)]
		[InlineData(false, false, false, false, true)]
		public void CapsulePointer_IsRejected_InEveryExplicitModalState(bool main, bool settings, bool decision, bool pause, bool management)
		{
			Assert.True(CycleCountdownPointerPolicy.IsExplicitModalBlocked(main, settings, decision, pause, management));
			Assert.False(CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(true));
			Assert.False(CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(true, false));
			Assert.True(CycleCountdownPointerPolicy.ShouldCloseHoverForForeignCoverage(true, false));
		}

		[Fact]
		public void HoverCoverage_IgnoresOwnHierarchyHits_AndClosesForForeignTopHit()
		{
			Assert.False(CycleCountdownPointerPolicy.IsPointerCoveredByForeignUi(false, false));
			Assert.False(CycleCountdownPointerPolicy.IsPointerCoveredByForeignUi(true, true));
			Assert.True(CycleCountdownPointerPolicy.IsPointerCoveredByForeignUi(true, false));
			Assert.False(CycleCountdownPointerPolicy.ShouldCloseHoverForForeignCoverage(false, false));
			Assert.True(CycleCountdownPointerPolicy.ShouldCloseHoverForForeignCoverage(false, true));
			Assert.True(CycleCountdownPointerPolicy.ShouldCloseHoverForForeignCoverage(true, true));
		}
	}
}
