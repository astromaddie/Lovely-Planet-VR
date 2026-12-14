using System;

class ControlsTest
{
    static void Expect(int actual, int expected)
    {
        if (actual != expected) throw new Exception("Expected " + expected + ", got " + actual);
    }

    static void CheckClearance()
    {
        const float reach = GunClearance.FlatReach * .30f;
        // Sweep out and back across the limit at each pitch. Check the
        // rear face against the actual capsule, including straight down.
        for (int pitch = -90; pitch <= 90; pitch++)
        {
            float y = (float)Math.Sin(pitch * Math.PI / 180);
            float surface = .4f + .6f * Math.Abs(y);
            float close = reach - .14f;
            float clamped = close + GunClearance.Push(close, y, .4f, 1);
            if (!(clamped >= surface + 1.85f && clamped <= surface + 1.87f))
                throw new Exception("Wrong limit for a hand inside the capsule");
            float previous = 0, previousDraw = 0, step = 0;
            for (int i = -100; i <= 100; i++)
            {
                float hand = surface + 1.85f - reach + (.25f - .005f * Math.Abs(i));
                float tip = hand + reach;
                float push = GunClearance.Push(tip, y, .4f, 1);
                float depth = tip + push;
                float delta = depth - previous;
                if (!(push >= 0 && depth - .141f - surface >= 1.709f))
                    throw new Exception("Shot too close at pitch " + pitch);
                if (i == 0 && push != 0) throw new Exception("Distant hand moved");
                if (Math.Abs(depth - Math.Max(tip, clamped)) > .000001f)
                    throw new Exception("Spawn missed the first clear point");
                if (i > -100 && (Math.Abs(delta) > .00501f || delta * i > 0))
                    throw new Exception("Spawn jumped or reversed");
                float draw = tip + push * GunClearance.DrawFraction(0);
                if (Math.Abs(draw - tip) > .000001f)
                    throw new Exception("Cube didn't start at the tip");
                if (i > -99 && i != 1 && Math.Abs(draw - previousDraw - step) > .00033f)
                    throw new Exception("Visible jump at the limit");
                previous = depth;
                step = draw - previousDraw;
                previousDraw = draw;
            }
        }
        Console.WriteLine("Gun clearance passed (181 pitches, 5 mm steps out and back)");
        float last = 0;
        for (int frame = 1; frame <= 6; frame++)
        {
            float f = GunClearance.DrawFraction(frame);
            if (frame < 4 ? !(f > last && f < 1) : f != 1)
                throw new Exception("Cube failed to catch up");
            last = f;
        }
        Console.WriteLine("Shot drawing passed (tip to moving cube in four frames)");
    }

    static void Main()
    {
        var input = new FrameVR.ButtonInput();
        Expect(input.Step(64, true, 0, false, false), 0);
        Expect(input.Step(0, true, .999f, false, false), FrameVR.Back);
        Expect(input.Step(64, true, 2, true, true), 0);
        Expect(input.Step(64, true, 2.99f, true, true), 0);
        Expect(input.Step(64, true, 3, true, true), FrameVR.Center);
        Expect(input.Step(64, true, 4, true, true), 0);
        Expect(input.Step(0, true, 5, true, true), 0);
        Expect(input.Step(64, true, 6, true, false), 0);
        Expect(input.Step(0, true, 7, true, false), FrameVR.Center);
        Expect(input.Step(64, true, 8, false, false), 0);
        Expect(input.Step(0, false, 8.5f, false, false), 0);
        Expect(input.Step(0, true, 10, false, false), 0);
        Expect(input.Step(2, true, 11, true, false), 0);
        Expect(input.Step(0, true, 12, true, false), 0);
        Expect(input.Step(2, true, 13, false, false), FrameVR.Back);
        Expect(input.Step(32, true, 14, true, false), FrameVR.Menu);
        Expect(input.Step(32, true, 15, true, true), 0);
        Expect(input.Step(2, true, 16, true, true), FrameVR.Menu);
        Expect(input.Step(64, true, 17, true, false), 0);
        Expect(input.Step(0, true, 17.2f, true, false), FrameVR.Back);
        Console.WriteLine("View tap, hold, release, focus loss and B/Menu routing passed");
        CheckClearance();
        var snap = new SnapTurn();
        Expect(snap.Step(1, false), 0);
        Expect(snap.Step(.65f, true), 0);
        Expect(snap.Step(1, true), 90);
        for (int i = 0; i < 12; ++i) Expect(snap.Step(1, true), 0);
        Expect(snap.Step(.3f, true), 0);
        Expect(snap.Step(-1, true), 0);
        Expect(snap.Step(-.29f, true), 0);
        Expect(snap.Step(-.8f, true), -90);
        Expect(snap.Step(0, false), 0);
        Expect(snap.Step(1, true), 90);
        Console.WriteLine("Snap turn passed (+90, hold, neutral, -90, pause)");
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
