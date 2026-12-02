using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class HammerChargeTest {
    [Theory]
    [InlineData(0f, 1f, 0.50f)]
    [InlineData(0.15f, 1f, 0.50f)]
    [InlineData(1.575f, 9.5f, 0.65f)]
    [InlineData(3f, 18f, 0.80f)]
    [InlineData(8f, 18f, 0.80f)]
    public void DamageAndHitChanceScaleWithCharge(float seconds, float damage, float hitChance) {
        float charge = HammerChargeState.GetCharge(seconds);
        Assert.Equal(damage, HammerChargeState.GetDamage(6f, charge), 4);
        Assert.Equal(hitChance, HammerChargeState.GetHitChance(charge), 4);
    }

    [Fact]
    public void RequiresAChargeAndAllowsOnlyOneReleasePerPress() {
        HammerChargeState state = new();
        Assert.False(state.TryRelease(1, 2, 230, out _));
        Assert.True(state.TryStart(2, 2, 230));
        Assert.False(state.TryStart(2.5, 2, 230));
        Assert.True(state.TryRelease(3.575, 2, 230, out float charge));
        Assert.Equal(0.5f, charge, 4);
        Assert.False(state.TryRelease(3.6, 2, 230, out _));
        Assert.False(state.TryStart(3.7, 2, 230));
        Assert.True(state.TryStart(4.2, 2, 230));
    }

    [Theory]
    [InlineData(3, 230)]
    [InlineData(2, 231)]
    public void SwitchingSlotsOrToolsCancelsCharge(int slot, int value) {
        HammerChargeState state = new();
        Assert.True(state.TryStart(1, 2, 230));
        Assert.False(state.TryRelease(3, slot, value, out float charge));
        Assert.Equal(0f, charge);
        Assert.False(state.IsCharging);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.75f, 0f)]
    [InlineData(1.875f, 0.30f)]
    [InlineData(3f, 0.60f)]
    public void StunProcChanceRemainsSeparateFromHitChance(float seconds, float expected) {
        Assert.Equal(expected, HammerChargeState.GetStunChance(HammerChargeState.GetCharge(seconds)), 4);
    }

    [Theory]
    [InlineData(-0.1f, 1f)]
    [InlineData(0f, 1f)]
    [InlineData(0.5f, 1.5f)]
    [InlineData(1f, 2f)]
    [InlineData(1.1f, 2f)]
    public void RandomStunDurationStaysBetweenOneAndTwoSeconds(float roll, float expected) {
        Assert.Equal(expected, HammerChargeState.GetStunDuration(roll), 4);
    }

    [Fact]
    public void HammerStunDoesNotStackOrShortenExistingStun() {
        ComponentLocomotion locomotion = new();
        Assert.False(locomotion.ApplyHammerStun(0f));
        Assert.True(locomotion.ApplyHammerStun(0.20f));
        Assert.False(locomotion.ApplyHammerStun(0.60f));
        Assert.True(locomotion.HammerStunActive);
        Assert.Equal(0.20f, locomotion.StunTime);

        ComponentLocomotion alreadyStunned = new() { StunTime = 0.8f };
        Assert.True(alreadyStunned.ApplyHammerStun(0.6f));
        Assert.Equal(0.8f, alreadyStunned.StunTime);
    }

    [Fact]
    public void SurvivalFurnitureRequestIsRejectedBeforeProcessingTargets() {
        // The permission check only needs GameMode. The normal constructor loads localized palette names.
        WorldSettings settings = (WorldSettings)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.GameMode = GameMode.Survival;
        SubsystemFurnitureBlockBehavior furniture = new() {
            m_subsystemGameInfo = new SubsystemGameInfo { WorldSettings = settings }
        };
        Assert.False(furniture.TryPrepareNetworkFurnitureHammer(null, null, default, out _, out _, out _, out _));
        Assert.False(furniture.CommitFurnitureHammer(null, null, null, default, 0, false));
        furniture.m_subsystemGameInfo.WorldSettings.GameMode = GameMode.Creative;
        Assert.True(furniture.CanCraftFurnitureWithHammer);
    }

    [Fact]
    public void StunBlackoutIsAQuietSinglePulseWithinTheStun() {
        Assert.Equal(0f, HammerChargeState.GetStunBlackoutFactor(0f, 0f));
        Assert.Equal(0f, HammerChargeState.GetStunBlackoutFactor(0.6f, 0.6f));
        Assert.Equal(1f, HammerChargeState.GetStunBlackoutFactor(0.6f, 0.56f), 4);
        float halfway = HammerChargeState.GetStunBlackoutFactor(0.6f, 0.28f);
        Assert.Equal(0.5f, halfway, 4);
        Assert.Equal(0f, HammerChargeState.GetStunBlackoutFactor(0.6f, 0f));
        Assert.InRange(HammerChargeState.GetStunBlackoutFactor(0.1f, 0.075f), 0.28f, 0.29f);
    }

    [Fact]
    public void TakingDamageCancelsChargeAndRequiresANewPress() {
        HammerChargeState state = new();
        Assert.True(state.TryStart(1, 2, 230));
        Assert.False(state.InterruptOnDamage(0f));
        Assert.True(state.IsCharging);
        Assert.True(state.InterruptOnDamage(0.1f));
        Assert.False(state.IsCharging);
        Assert.False(state.TryRelease(2, 2, 230, out _));
        Assert.False(state.InterruptOnDamage(0.1f));
        Assert.True(state.TryStart(2.5, 2, 230));
        Assert.True(state.TryRelease(2.6, 2, 230, out float charge));
        Assert.Equal(0f, charge);
    }

    [Fact]
    public void WindupContinuesMovingThroughoutTheCharge() {
        Assert.Equal(0f, HammerChargeState.GetWindupProgress(0f));
        Assert.InRange(HammerChargeState.GetWindupProgress(0.5f), 0.20f, 0.30f);
        Assert.InRange(HammerChargeState.GetWindupProgress(1.5f), 0.55f, 0.65f);
        Assert.InRange(HammerChargeState.GetWindupProgress(2.5f), 0.90f, 0.96f);
        Assert.Equal(1f, HammerChargeState.GetWindupProgress(3f));
        Assert.Equal(1f, HammerChargeState.GetWindupProgress(5f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.75f)]
    [InlineData(1f)]
    public void SwingAttacksQuicklyFromReleasePoseAndRecoversMoreSlowly(float windup) {
        Assert.Equal(windup, HammerChargeState.GetSwingPose(windup, 0f), 5);
        Assert.InRange(HammerChargeState.SwingImpactSeconds, 0.09f, 0.12f);
        float impact = HammerChargeState.GetSwingPose(windup, HammerChargeState.SwingImpactSeconds);
        Assert.Equal(HammerChargeState.SwingFollowThrough, impact, 5);
        Assert.True(HammerChargeState.GetSwingPose(windup, 0.02f) < windup);
        Assert.InRange(HammerChargeState.GetSwingPose(windup, 0.09f), impact, windup);
        Assert.InRange(HammerChargeState.GetSwingPose(windup, 0.20f), impact, -0.45f);
        Assert.Equal(0f, HammerChargeState.GetSwingPose(windup, HammerChargeState.SwingAnimationSeconds), 5);
    }

    [Fact]
    public void HammerCameraDipsAtImpactAndReturnsWithoutOvershoot() {
        float impact = HammerChargeState.SwingImpactSeconds;
        float end = HammerChargeState.SwingAnimationSeconds;
        float Pitch(float seconds) => HammerChargeState.GetSwingViewPitch(1f, seconds);
        Assert.Equal(0f, Pitch(float.PositiveInfinity));
        Assert.Equal(0f, Pitch(-0.1f));
        Assert.Equal(0f, Pitch(0f));
        float peak = Pitch(impact);
        Assert.InRange(Engine.MathUtils.RadToDeg(peak), -4.01f, -3.99f);
        Assert.InRange(Pitch(impact * 0.5f), peak, 0f);
        Assert.InRange(Pitch((impact + end) * 0.5f), peak, 0f);
        Assert.Equal(0f, Pitch(end));
        float tap = HammerChargeState.GetSwingViewPitch(0f, impact);
        Assert.InRange(Engine.MathUtils.RadToDeg(tap), -1.51f, -1.49f);
        Engine.Vector3 forward = Engine.Vector3.TransformNormal(-Engine.Vector3.UnitZ, Engine.Matrix.CreateRotationX(peak));
        Assert.True(forward.Y < 0f);
    }

    [Fact]
    public void ReplicatedStunTimerCanAdvanceWithoutRunningMovement() {
        ComponentLocomotion target = new();
        Assert.True(target.ApplyHammerStun(2f, fromNetwork: true));
        target.AdvanceStunTimers(0.75f);
        Assert.True(target.HammerStunActive);
        Assert.Equal(1.25f, target.StunTime);
        target.AdvanceStunTimers(1.25f);
        Assert.False(target.HammerStunActive);
        Assert.Equal(0f, target.StunTime);
        Assert.True(target.HammerStunProtected);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.75f)]
    [InlineData(2f)]
    public void HitResultRoundTripsOptionalStunAnimationFields(float duration) {
        Game.Network.HitValuePacket packet = new(Engine.Vector3.Zero, Engine.Vector3.UnitY, Engine.Color.White, "hit", true, 3) {
            HammerStunTargetId = duration > 0f ? 42 : 0,
            HammerStunDuration = duration
        };
        Game.Network.PacketStreamWriter writer = new();
        packet.Serialize(new Game.Network.PacketSerializer(writer));
        Game.Network.HitValuePacket decoded = new();
        decoded.Serialize(new Game.Network.PacketSerializer(new Game.Network.PacketStreamReader(writer.Data())));
        Assert.Equal(packet.HammerStunTargetId, decoded.HammerStunTargetId);
        Assert.Equal(duration, decoded.HammerStunDuration);
        Assert.Equal(3, decoded.m_attackerPlayerIndex);
    }

    [Fact]
    public void HammerStunProtectionPersistsAfterControlReturns() {
        ComponentLocomotion target = new();
        var advance = typeof(ComponentLocomotion).GetMethod("AdvanceHammerStun",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.True(target.ApplyHammerStun(1.2f));
        advance.Invoke(target, [1.2f]);
        Assert.False(target.HammerStunActive);
        Assert.True(target.HammerStunProtected);
        advance.Invoke(target, [2.9f]);
        Assert.False(target.ApplyHammerStun(1.2f));
        advance.Invoke(target, [0.11f]);
        Assert.False(target.HammerStunProtected);
        Assert.True(target.ApplyHammerStun(1.2f));
    }

    [Fact]
    public void PlayerViewTurnsAndSettlesBeforeControlReturns() {
        const float duration = 1.2f;
        Assert.Equal(Engine.Vector3.Zero, HammerChargeState.GetStunViewAngles(duration, duration));
        var firstTurn = HammerChargeState.GetStunViewAngles(duration, 1.04f);
        var recoveryTurn = HammerChargeState.GetStunViewAngles(duration, 0.5f);
        Assert.True(firstTurn.X > 0.1f);
        Assert.True(recoveryTurn.X < 0f);
        Assert.True(HammerChargeState.GetStunViewAngles(duration, 0.02f).Length() < 0.01f);
        Assert.Equal(Engine.Vector3.Zero, HammerChargeState.GetStunViewAngles(duration, 0f));
        Assert.Equal(1f, HammerChargeState.GetStunBlackoutFactor(duration, 1.16f), 4);
        Assert.Equal(0f, HammerChargeState.GetStunBlackoutFactor(duration, 0f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.20f)]
    [InlineData(0.50f)]
    [InlineData(0.75f)]
    [InlineData(1f)]
    public void HammerWindupLiftsTheHandleEndWithoutPushingOrSliding(float pose) {
        Engine.Vector3 rotation = new(0.04f, 0.6981317f, -0.02f);
        Engine.Vector3 offset = new(0.5f, -0.5f, -0.6f);
        const float scale = 0.4f;
        Engine.Vector3 handleEnd = new(0f, -scale, 0f);
        Engine.Matrix rest = HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, scale, 0f);
        Engine.Matrix windup = HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, scale, pose);
        Engine.Vector3 lift = Engine.Vector3.Transform(handleEnd, windup) - Engine.Vector3.Transform(handleEnd, rest);
        Assert.Equal(0f, lift.X, 5);
        Assert.Equal(0f, lift.Z, 5);
        Assert.InRange(lift.Y, -0.00001f, 0.28f);
        Assert.InRange(windup.Right.Length(), 0.99999f, 1.00001f);
        Assert.InRange(windup.Up.Length(), 0.99999f, 1.00001f);
        Assert.InRange(windup.Forward.Length(), 0.99999f, 1.00001f);
    }

    [Fact]
    public void ReadyHammerHeadTurnsSlightlyLeftWithoutMovingTheHandle() {
        Engine.Vector3 rotation = new(0.04f, 0.6981317f, -0.02f);
        Engine.Vector3 offset = new(0.5f, -0.5f, -0.6f);
        Engine.Matrix original = Engine.Matrix.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z);
        Engine.Matrix rest = HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, 0f);
        Assert.Equal(offset.X, rest.Translation.X);
        Assert.InRange(rest.Translation.Y - offset.Y, 0.08f, 0.15f);
        Assert.Equal(offset.Z, rest.Translation.Z);
        Assert.Equal(original.Up, rest.Up);
        Assert.InRange(rest.Forward.X - original.Forward.X, 0.12f, 0.25f);
        float recovered = HammerChargeState.GetSwingPose(1f, HammerChargeState.SwingAnimationSeconds);
        Assert.Equal(rest, HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, recovered));
    }

    [Theory]
    [InlineData(0.35f)]
    [InlineData(0.72f)]
    [InlineData(1f)]
    public void WindupTiltsAsOnePieceWithoutTwistingAroundTheHandle(float pose) {
        Engine.Vector3 rotation = new(0f, 0.6981317f, 0f);
        Engine.Matrix rest = HammerChargeState.GetFirstPersonHammerTransform(rotation, Engine.Vector3.Zero, 0.4f, 0f);
        Engine.Matrix windup = HammerChargeState.GetFirstPersonHammerTransform(rotation, Engine.Vector3.Zero, 0.4f, pose);
        // The rotation taking the rest handle to the raised one also takes the rest head to the raised head.
        Engine.Vector3 axis = Engine.Vector3.Normalize(Engine.Vector3.Cross(rest.Up, windup.Up));
        float angle = MathF.Acos(Engine.Vector3.Dot(rest.Up, windup.Up));
        Engine.Matrix tilt = Engine.Matrix.CreateFromAxisAngle(axis, angle);
        Assert.InRange(angle / pose, 0.65f, 0.70f);
        Assert.True(Engine.Vector3.Distance(Engine.Vector3.TransformNormal(rest.Forward, tilt), windup.Forward) < 0.0001f);
    }

    [Fact]
    public void HammerHeadPitchesBackWithoutSidewaysRotationThenStrikesForward() {
        Engine.Vector3 rotation = new(0f, 0.6981317f, 0f);
        Engine.Vector3 offset = new(0.5f, -0.5f, -0.6f);
        Engine.Vector3 head = new(0f, 0.24f * 0.8f, 0f);
        Engine.Vector3 HeadAt(float pose) => Engine.Vector3.Transform(head, HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, pose));
        // The camera looks down -Z: increasing Z draws the head back toward the player.
        Engine.Vector2 Project(Engine.Vector3 point) => new(point.X / -point.Z, point.Y / -point.Z);
        Engine.Vector3 rest = HeadAt(0f);
        Engine.Vector3 last = rest;
        for (int step = 1; step <= 30; step++) {
            Engine.Vector3 next = HeadAt(HammerChargeState.GetWindupProgress(step * 0.1f));
            Assert.Equal(rest.X, next.X, 5);
            Assert.True(next.Z > last.Z && next.Y > last.Y);
            last = next;
        }
        Assert.True(last.Z - rest.Z > 0.35f);
        Assert.True(last.Y - rest.Y > 0.10f);
        Engine.Matrix full = HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, 1f);
        Assert.Equal(0f, full.Up.X, 5);
        Assert.True(full.Up.Z > 0.60f);
        Engine.Vector3 impact = HeadAt(HammerChargeState.SwingFollowThrough);
        Assert.True(impact.Z < rest.Z - 0.03f);
        Assert.True(Project(impact).Y < Project(last).Y - 0.25f);
    }

    [Fact]
    public void HammerPoseClampsExcessMotion() {
        Engine.Vector3 rotation = new(0f, 0.6981317f, 0f);
        Engine.Vector3 offset = new(0.5f, -0.5f, -0.6f);
        Engine.Matrix full = HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, 1f);
        Assert.Equal(full, HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, 3f));
        Engine.Matrix impact = HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, HammerChargeState.SwingFollowThrough);
        Assert.Equal(impact, HammerChargeState.GetFirstPersonHammerTransform(rotation, offset, 0.4f, -3f));
        Assert.Equal(HammerChargeState.SwingFollowThrough, HammerChargeState.GetSwingPose(1f, HammerChargeState.SwingImpactSeconds), 5);
        Assert.InRange(HammerChargeState.GetHandLiftAngle(1f), 2f, 2.1f);
        Assert.Equal(HammerChargeState.GetHandLiftAngle(1f), HammerChargeState.GetHandLiftAngle(3f));
        Assert.Equal(HammerChargeState.GetHandLiftAngle(HammerChargeState.SwingFollowThrough), HammerChargeState.GetHandLiftAngle(-3f));
    }

    [Fact]
    public void CanceledWindupCannotReleaseAndSwingCostScales() {
        HammerChargeState state = new();
        Assert.True(state.TryStart(1, 2, 230));
        state.Cancel();
        Assert.False(state.TryRelease(2, 2, 230, out _));
        Assert.Equal(0.005f, HammerChargeState.GetFoodCost(0f), 6);
        Assert.Equal(0.025f, HammerChargeState.GetFoodCost(1f), 6);
    }
}
