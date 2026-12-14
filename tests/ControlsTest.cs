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
    }
}
