using System.Collections.Generic;
using System.Numerics;
using Content.Server._CE.ZLevels.Core;
using Content.Shared._CE.ZLevels.Core.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.IntegrationTests.Tests._CE.ZLevels;

[TestFixture]
public sealed class ZLevelsIntegrationTest
{
    [Test]
    public async Task NetworkMovementLookupAndCleanup()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entManager = server.ResolveDependency<IEntityManager>();
        var map = entManager.System<SharedMapSystem>();
        var transform = entManager.System<SharedTransformSystem>();
        var lookup = entManager.System<EntityLookupSystem>();
        var zLevels = entManager.System<CEZLevelsSystem>();

        await server.WaitAssertion(() =>
        {
            var lowerMap = map.CreateMap(out var lowerMapId);
            var middleMap = map.CreateMap(out var middleMapId);
            var upperMap = map.CreateMap(out var upperMapId);
            var ordinaryMap = map.CreateMap(out var ordinaryMapId);

            var network = zLevels.CreateMapNetwork();
            var unorderedMaps = new Dictionary<EntityUid, int>
            {
                [upperMap] = 1,
                [lowerMap] = -1,
                [middleMap] = 0,
            };

            Assert.That(zLevels.TryAddMapsIntoNetwork(network, unorderedMaps), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(network.Comp.SortedMin, Is.EqualTo(-1));
                Assert.That(network.Comp.SortedMax, Is.EqualTo(1));
                Assert.That(network.Comp.SortedZLevels, Is.EqualTo(new[] { lowerMap, middleMap, upperMap }));
                Assert.That(zLevels.IsSameZNetwork(lowerMapId, upperMapId), Is.True);
                Assert.That(zLevels.IsSameZNetwork(lowerMapId, ordinaryMapId), Is.False);
                Assert.That(zLevels.GetAllNetworkMapIds(middleMapId),
                    Is.EquivalentTo(new[] { lowerMapId, middleMapId, upperMapId }));
            });

            var lowerZMap = entManager.GetComponent<CEZMapComponent>(lowerMap);
            var middleZMap = entManager.GetComponent<CEZMapComponent>(middleMap);
            var upperZMap = entManager.GetComponent<CEZMapComponent>(upperMap);
            Assert.Multiple(() =>
            {
                Assert.That(lowerZMap.MapAbove, Is.EqualTo(middleMap));
                Assert.That(lowerZMap.MapBelow, Is.Null);
                Assert.That(middleZMap.MapAbove, Is.EqualTo(upperMap));
                Assert.That(middleZMap.MapBelow, Is.EqualTo(lowerMap));
                Assert.That(upperZMap.MapAbove, Is.Null);
                Assert.That(upperZMap.MapBelow, Is.EqualTo(middleMap));
            });

            var position = new Vector2(2f, 3f);
            var mover = entManager.CreateEntityUninitialized(null, new MapCoordinates(position, upperMapId));
            var zPhysics = entManager.AddComponent<CEZPhysicsComponent>(mover);
            entManager.InitializeAndStartEntity(mover, upperMapId);

            Assert.That(zPhysics.CurrentZLevel, Is.EqualTo(1));
            Assert.That(zLevels.TryMove(mover, -1), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(transform.GetMapId(mover), Is.EqualTo(middleMapId));
                Assert.That(zPhysics.CurrentZLevel, Is.Zero);
                Assert.That(entManager.EntityExists(mover), Is.True);
            });

            var otherLevelEntity = entManager.SpawnEntity(null, new MapCoordinates(position, lowerMapId));
            var entitiesOnMiddle = lookup.GetEntitiesInRange(
                new MapCoordinates(position, middleMapId),
                0.1f,
                LookupFlags.All);
            Assert.Multiple(() =>
            {
                Assert.That(entitiesOnMiddle, Does.Contain(mover));
                Assert.That(entitiesOnMiddle, Does.Not.Contain(otherLevelEntity));
            });

            zPhysics.LocalPosition = 0.75f;
            zPhysics.Velocity = 2f;
            transform.SetMapCoordinates(mover, new MapCoordinates(position, ordinaryMapId));
            Assert.Multiple(() =>
            {
                Assert.That(zPhysics.CurrentZLevel, Is.Zero);
                Assert.That(zPhysics.LocalPosition, Is.Zero);
                Assert.That(zPhysics.Velocity, Is.Zero);
                Assert.That(zPhysics.Sleeping, Is.True);
                Assert.That(entManager.EntityExists(mover), Is.True);
            });

            map.DeleteMap(upperMapId);
            Assert.Multiple(() =>
            {
                Assert.That(network.Comp.ZLevelByEntity, Does.Not.ContainKey(upperMap));
                Assert.That(network.Comp.ZLevels, Does.Not.ContainKey(1));
                Assert.That(network.Comp.SortedMax, Is.Zero);
                Assert.That(middleZMap.MapAbove, Is.Null);
            });

            map.DeleteMap(lowerMapId);
            map.DeleteMap(middleMapId);
            map.DeleteMap(ordinaryMapId);
        });

        await server.WaitRunTicks(1);
        await pair.CleanReturnAsync();
    }
}
