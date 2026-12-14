using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Only the staged UnityScript assembly changes. Resolve signatures from
// the player's own assemblies so Unity 4 never sees a desktop CLR reference.
class Patch
{
    static ModuleDefinition game;
    static TypeDefinition vr;

    static MethodDefinition Method(string type, string name)
    {
        return game.GetType(type).Methods.Single(m => m.Name == name);
    }

    static MethodReference Hook(string name)
    {
        return game.ImportReference(vr.Methods.Single(m => m.Name == name));
    }

    static void Guard(MethodDefinition method, string name, bool requireAim)
    {
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        if (requireAim) il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, Hook(name)));
        il.InsertBefore(first, il.Create(requireAim ? OpCodes.Brtrue : OpCodes.Brfalse, first));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
    }

    static void Before(MethodDefinition method, string name)
    {
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Call, Hook(name)));
    }

    static Instruction Call(MethodDefinition method, string type, string name)
    {
        return method.Body.Instructions.Single(i => {
            var target = i.Operand as MethodReference;
            return target != null && target.DeclaringType.FullName == type && target.Name == name;
        });
    }

    static void Main(string[] args)
    {
        game = ModuleDefinition.ReadModule(args[0]);
        vr = ModuleDefinition.ReadModule(args[1]).GetType("FrameVR");
        Before(Method("GameManagerScript", "Awake"), "Boot");
        Before(Method("FPSInputController", "reset"), "ResetTurn");

        foreach (var method in new[] { Method("SnowFloorScript", "Update"),
                 Method("SnowFloorScript", "reset"), Method("GoodDudeScript", "reset") })
        {
            var scale = Call(method, "UnityEngine.Transform", "set_localScale");
            scale.OpCode = OpCodes.Call;
            scale.Operand = Hook("SetScale");
        }

        // Screen-space input and the emulated pad can otherwise both fire.
        foreach (var name in new[] {"GetTriggerKeyDown", "GetJumpKey", "GetBackKeyUp",
                 "GetRestartKeyUp", "GetLeftKeyUp", "GetRightKeyUp", "GetUpKeyUp",
                 "GetDownKeyUp", "GetLookKeyUp"})
        {
            var m = Method("InputScript", name);
            m.Body = new MethodBody(m);
            var il = m.Body.GetILProcessor();
            il.Emit(OpCodes.Call, Hook(name));
            il.Emit(OpCodes.Ret);
        }
        foreach (var type in new[] {"MainMenuScript", "OptionsMenuScript", "FPSInputController"})
        {
            foreach (var i in Method(type, "Update").Body.Instructions)
            {
                var target = i.Operand as MethodReference;
                if (target != null && target.DeclaringType.FullName == "UnityEngine.Input"
                    && target.Name == "GetAxis") i.Operand = Hook("Axis");
            }
        }
        foreach (var i in Method("IntroTitleScript", "Update").Body.Instructions)
        {
            var target = i.Operand as MethodReference;
            if (target != null && target.Name == "GetButtonUp") i.Operand = Hook("Intro");
        }
        // The board owns its private selection. Change it before the game
        // reads the trigger or a horizontal step in this update.
        var options = Method("OptionsMenuScript", "Update");
        var board = options.Body.GetILProcessor();
        var begin = options.Body.Instructions[0];
        var selected = options.DeclaringType.Fields.Single(f => f.Name == "selected");
        board.InsertBefore(begin, board.Create(OpCodes.Ldarg_0));
        board.InsertBefore(begin, board.Create(OpCodes.Ldarg_0));
        board.InsertBefore(begin, board.Create(OpCodes.Ldflda, selected));
        board.InsertBefore(begin, board.Create(OpCodes.Call, Hook("OptionInput")));
        foreach (string key in new[] {"Left", "Right", "Up", "Down"})
        {
            var owner = key == "Up" || key == "Down" ? "MainMenuScript" : "OptionsMenuScript";
            foreach (var i in Method(owner, "Update").Body.Instructions)
            {
                var target = i.Operand as MethodReference;
                if (target != null && target.DeclaringType.Name == "InputScript"
                    && target.Name == "Get" + key + "Key") i.Operand = Hook("Hold" + key);
            }
        }
        var look = Method("MouseLook", "Update");
        look.Body = new MethodBody(look);
        look.Body.GetILProcessor().Emit(OpCodes.Ret);

        // The motor divides displacement by deltaTime even when time is stopped.
        Guard(Method("CharacterMotor", "UpdateFunction"), "Paused", false);
        var update = Method("FPSInputController", "Update");
        var code = update.Body.GetILProcessor();
        var move = update.Body.Instructions.Single(i => i.OpCode == OpCodes.Stfld
            && ((FieldReference)i.Operand).Name == "inputMoveDirection");
        code.InsertBefore(move, code.Create(OpCodes.Call, Hook("Move")));

        // Keep the game's shot pool, effects and velocity. Put the tracked
        // transform in place before the game reads it, even on the first shot.
        var fire = Method("Gun", "pullTrigger");
        Guard(fire, "Aim", true);
        var spawn = Call(fire, "LevelManagerScript", "spawnBullet");
        var reach = fire.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldc_R4
            && (float)i.Operand == 2.25f && i.Offset < spawn.Offset);
        reach.OpCode = OpCodes.Call;
        reach.Operand = Hook("Reach");
        var velocity = Call(fire, "UnityEngine.Rigidbody", "set_velocity");
        var shot = fire.Body.GetILProcessor();
        var load = shot.Create(OpCodes.Ldloc_0);
        shot.InsertAfter(velocity, load);
        shot.InsertAfter(load, shot.Create(OpCodes.Call, Hook("Shot")));
        // Scripted runs mustn't write progress or settings to the player's profile.
        if (vr.Methods.Any(m => m.Name == "TestInput"))
        {
            foreach (var method in game.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
            {
                var body = method.Body.GetILProcessor();
                foreach (var i in method.Body.Instructions.ToArray())
                {
                    var call = i.Operand as MethodReference;
                    if (call == null || call.DeclaringType.FullName != "UnityEngine.PlayerPrefs"
                        || !call.Name.StartsWith("Set")) continue;
                    if (call.Parameters.Count != 2) throw new System.InvalidOperationException(call.FullName);
                    i.OpCode = OpCodes.Pop;
                    i.Operand = null;
                    body.InsertAfter(i, body.Create(OpCodes.Pop));
                }
            }
        }
        game.Write(args[2]);
    }
}
