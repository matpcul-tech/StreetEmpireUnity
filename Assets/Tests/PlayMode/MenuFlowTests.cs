// One tap on a shift card leaves the menu, and an empty room list says so.
using System;
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    public class MenuFlowTests
    {
        GameObject host;
        Func<int, int, bool> previous;

        [SetUp]
        public void Begin()
        {
            previous = TitleScreen.ShiftSpawn;
        }

        [TearDown]
        public void End()
        {
            if (host != null) UnityEngine.Object.Destroy(host);
            TitleScreen.ShiftSpawn = previous;
        }

        IEnumerator Title()
        {
            host = new GameObject("Menu Flow");
            host.AddComponent<TitleScreen>();
            yield return null;
        }

        TitleScreen T => host.GetComponent<TitleScreen>();

        [UnityTest]
        public IEnumerator OneTapOnAShiftCardSpawnsOnce()
        {
            yield return Title();
            int taps = 0;
            int role = -1;
            int look = -1;
            TitleScreen.ShiftSpawn = (index, chosen) =>
            {
                taps++;
                role = index;
                look = chosen;
                return true;
            };
            Assert.IsTrue(T.OpenShifts());
            Assert.AreEqual(MenuShell.TabShifts, T.Tab);
            T.LookIndex = 1;
            Assert.IsTrue(T.PressShift(2));
            Assert.AreEqual(1, taps);
            Assert.AreEqual(2, role);
            Assert.AreEqual(1, look);
            Assert.AreEqual(TitleScreen.Mode.Loading, T.Current);
            Assert.IsFalse(T.PressShift(2), "a second tap does not spawn again");
            Assert.AreEqual(1, taps);
        }

        [UnityTest]
        public IEnumerator PortalWithNoRoomsUsesTheEmptyLine()
        {
            yield return Title();
            T.PrepareOnline();
            T.ShowPortal(new string[0], new string[0], MenuShell.EmptyRooms);
            Assert.IsTrue(T.PortalReady);
            Assert.AreEqual(MenuShell.EmptyRooms, T.PortalNote);
            Assert.AreEqual(0, T.PortalLines.Length);
            Assert.IsFalse(T.PortalNote.Contains("0/"));
        }
    }
}
