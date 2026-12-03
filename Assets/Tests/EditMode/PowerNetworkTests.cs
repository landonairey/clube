using System.Collections.Generic;
using Clube.Core;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>
    /// The power network (GL982): a water wheel's power runs along drive shafts laid in a line from its axle to the machine
    /// at the end (the grind wheel's hook, GL983), and the river current that turns the wheel.
    /// </summary>
    public class PowerNetworkTests
    {
        private static readonly Vector2 AlongX = new Vector2(1f, 0f);
        private static readonly Vector2 AlongZ = new Vector2(0f, 1f);

        private static PowerNode Wheel(float x, float z, Vector2 axle, bool running = true, float y = 0f)
        {
            return new PowerNode(PowerRole.Source, new Vector3(x + 0.5f, y, z + 0.5f), axle, running);
        }

        private static PowerNode Shaft(float x, float z, Vector2 axle, float y = 0f)
        {
            return new PowerNode(PowerRole.Shaft, new Vector3(x + 0.5f, y, z + 0.5f), axle);
        }

        private static PowerNode Machine(float x, float z, float y = 0f)
        {
            return new PowerNode(PowerRole.Machine, new Vector3(x + 0.5f, y, z + 0.5f), default);
        }

        private static List<bool> Solve(params PowerNode[] nodes)
        {
            var powered = new List<bool>();
            PowerNetwork.Solve(nodes, powered);
            return powered;
        }

        [Test]
        public void AShaftLineFromARunningWheel_PowersTheMachineAtItsEnd()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongX), Shaft(1, 0, AlongX), Shaft(2, 0, AlongX), Shaft(3, 0, AlongX), Machine(4, 0));
            CollectionAssert.AreEqual(new[] { true, true, true, true, true }, powered);
        }

        [Test]
        public void AStoppedWheel_PowersNothing()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongX, running: false), Shaft(1, 0, AlongX), Machine(2, 0));
            CollectionAssert.AreEqual(new[] { false, false, false }, powered);
        }

        [Test]
        public void AGapInTheLine_StopsThePower()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongX), Shaft(1, 0, AlongX), Shaft(3, 0, AlongX), Machine(4, 0));
            CollectionAssert.AreEqual(new[] { true, true, false, false }, powered);
        }

        [Test]
        public void AShaftTurnedAcrossTheLine_DoesNotCarryIt()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongX), Shaft(1, 0, AlongZ), Machine(2, 0));
            CollectionAssert.AreEqual(new[] { true, false, false }, powered);
        }

        [Test]
        public void AShaftBesideTheWheelsRim_IsNotOnItsAxle()
        {
            // The wheel's axle runs along x; a shaft off its side (along z) doesn't meet it, whichever way it lies.
            List<bool> powered = Solve(Wheel(0, 0, AlongX), Shaft(0, 1, AlongZ), Machine(0, 2));
            CollectionAssert.AreEqual(new[] { true, false, false }, powered);
        }

        [Test]
        public void TheWheelDrivesBothEndsOfItsAxle()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongZ), Shaft(0, 1, AlongZ), Machine(0, 2), Shaft(0, -1, AlongZ), Machine(0, -2));
            CollectionAssert.AreEqual(new[] { true, true, true, true, true }, powered);
        }

        [Test]
        public void AMachineTakesPowerFromAnySide_ButDoesNotPassItOn()
        {
            // A shaft along z meets the machine from below; the machine's neighbour and the shaft past it get nothing.
            List<bool> powered = Solve(Wheel(0, 0, AlongZ), Shaft(0, 1, AlongZ), Machine(0, 2), Machine(1, 2), Shaft(0, 3, AlongZ));
            CollectionAssert.AreEqual(new[] { true, true, true, false, false }, powered);
        }

        [Test]
        public void DiagonalNeighbours_DoNotMeet()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongX), Machine(1, 1));
            CollectionAssert.AreEqual(new[] { true, false }, powered);
        }

        [Test]
        public void AWheelOnTheRiverBed_MeetsAShaftOnTheBank_ButNotUpACliff()
        {
            List<bool> bank = Solve(Wheel(0, 0, AlongX, y: -1.2f), Shaft(1, 0, AlongX), Machine(2, 0));
            CollectionAssert.AreEqual(new[] { true, true, true }, bank);
            List<bool> cliff = Solve(Wheel(0, 0, AlongX, y: -3f), Shaft(1, 0, AlongX), Machine(2, 0));
            CollectionAssert.AreEqual(new[] { true, false, false }, cliff);
        }

        [Test]
        public void TwoNetworks_KeepApart()
        {
            List<bool> powered = Solve(Wheel(0, 0, AlongX), Machine(1, 0), Wheel(10, 0, AlongX, running: false), Machine(11, 0));
            CollectionAssert.AreEqual(new[] { true, true, false, false }, powered);
        }

        [Test]
        public void AxisOfYaw_RunsAlongZAtNoTurnAndXAtAQuarter()
        {
            Assert.That(PowerNode.AxisOfYaw(0f).y, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PowerNode.AxisOfYaw(90f).x, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void RiverCurrent_PushesPaddlesAcrossIt_NotAlongIt()
        {
            var flow = new Vector2(0.8f, 0f);
            Assert.That(RiverCurrent.Push(flow, new Vector2(1f, 0f)), Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(RiverCurrent.Push(flow, new Vector2(-1f, 0f)), Is.EqualTo(-0.8f).Within(1e-5f));
            Assert.That(RiverCurrent.Push(flow, new Vector2(0f, 1f)), Is.EqualTo(0f));
            Assert.That(RiverCurrent.Push(Vector2.zero, new Vector2(1f, 0f)), Is.EqualTo(0f));
        }

        [Test]
        public void RiverCurrent_RunsOnlyInRiverCells()
        {
            const int size = 3;
            int cells = size * size;
            var map = new WaterMap
            {
                Origin = float2.zero,
                CellSize = 1f,
                Size = new int2(size, size),
                Carve = new NativeArray<float>(cells, Allocator.Temp),
                Surface = new NativeArray<float>(cells, Allocator.Temp),
                Depth = new NativeArray<float>(cells, Allocator.Temp),
                Kind = new NativeArray<byte>(cells, Allocator.Temp),
                Flow = new NativeArray<float2>(cells, Allocator.Temp),
                LakeDistance = new NativeArray<byte>(cells, Allocator.Temp),
                RiverDistance = new NativeArray<byte>(cells, Allocator.Temp),
            };
            try
            {
                // Row z = 0 a river flowing along x, row z = 1 a lake, row z = 2 dry.
                for (int x = 0; x < size; x++)
                {
                    map.Kind[x] = (byte)WaterKind.River;
                    map.Surface[x] = 2f;
                    map.Depth[x] = 1f;
                    map.Flow[x] = new float2(0.9f, 0f);
                    map.Kind[x + size] = (byte)WaterKind.Lake;
                    map.Surface[x + size] = 2f;
                    map.Depth[x + size] = 1f;
                }
                Assert.That(RiverCurrent.TryAt(map, 1.5f, 0.5f, out float surface, out Vector2 flow), Is.True);
                Assert.That(surface, Is.EqualTo(2f).Within(1e-4f));
                Assert.That(flow.x, Is.EqualTo(0.9f).Within(1e-5f));
                Assert.That(RiverCurrent.TryAt(map, 1.5f, 1.5f, out _, out _), Is.False, "a lake is still water");
                Assert.That(RiverCurrent.TryAt(map, 1.5f, 2.5f, out _, out _), Is.False, "dry land");
                Assert.That(RiverCurrent.TryAt(WaterMap.None, 1.5f, 0.5f, out _, out _), Is.False, "no map");
            }
            finally
            {
                map.Dispose();
            }
        }
    }
}
