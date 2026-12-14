using System;

class ControlsTest
{
    static void Expect(int actual, int expected)
    {
        if (actual != expected) throw new Exception("Expected " + expected + ", got " + actual);
    }

    static void Main()
    {
        var snap = new SnapTurn();
        Expect(snap.Step(1, false), 0);
        Expect(snap.Step(.65f, true), 0);
        Expect(snap.Step(1, true), 45);
        for (int i = 0; i < 12; ++i) Expect(snap.Step(1, true), 0);
        Expect(snap.Step(.3f, true), 0);
        Expect(snap.Step(-1, true), 0);
        Expect(snap.Step(-.29f, true), 0);
        Expect(snap.Step(-.8f, true), -45);
        Expect(snap.Step(0, false), 0);
        Expect(snap.Step(1, true), 45);
        Console.WriteLine("Snap turn passed (+45, hold, neutral, -45, pause)");
        var hit = new MenuHit();
        Expect(hit.Test(0, 0, -1, 1, 0, 0, 1, 1, 0) ? 1 : 0, 0); // parallel
        Expect(hit.Test(0, 0, 1, 0, 0, 1, 1, 1, 0) ? 1 : 0, 0); // behind
        Expect(hit.Test(0, 1.01f, -1, 0, 0, 1, 1, 1, 0) ? 1 : 0, 0);
        Expect(hit.Test(-1.01f, 0, -1, 0, 0, 1, 1, 1, 0) ? 1 : 0, 0);
        hit.Test(-2, 1, -4, .6f, 0, .8f, 1, 1, 7); // upper right corner
        Expect(hit.index, 7);
        Expect((int)hit.distance, 5);
        hit.Test(-2, 0, -2, .6f, 0, .8f, 1, 1, 4);
        hit.Test(0, 0, -9, 0, 0, 1, 1, 1, 8);
        Expect(hit.index, 4);
        Expect(hit.horizontal < 0 ? 1 : 0, 1);
        Console.WriteLine("Menu ray passed (bounds, depth, direction, nearest item, side)");
    }
}
