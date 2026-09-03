using Content.Client.Viewport;
using NUnit.Framework;
using Robust.Shared.Graphics;

namespace Content.Tests.Client._CE.ZLevels;

[TestFixture]
public sealed class ScalingViewportProjectionTest
{
    [Test]
    public void ZPassUsesControlEyeForInputProjection()
    {
        var controlEye = new Eye();
        var renderedEye = new ScalingViewport.ZEye(-1f, -1f, 1f);

        Assert.That(ScalingViewport.GetInputEye(controlEye, renderedEye), Is.SameAs(controlEye));
    }

    [Test]
    public void OrdinaryViewportKeepsItsOwnEyeForInputProjection()
    {
        var controlEye = new Eye();
        var renderedEye = new Eye();

        Assert.That(ScalingViewport.GetInputEye(controlEye, renderedEye), Is.SameAs(renderedEye));
    }
}
