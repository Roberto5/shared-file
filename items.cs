// <mdk sortorder="4" />
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using VRage;
using VRage.Collections;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

namespace IngameScript
{
    public partial class Program : MyGridProgram
    {
        public class item
        {
            public MyItemType Type;
            public MyFixedPoint Amount;

            public item(MyItemType type, MyFixedPoint amount)
            {
                Type = type;
                Amount = amount;
            }
            public override string ToString()
            {
                return $"{Type.SubtypeId} : {Amount}";
            }
        }
    }
}