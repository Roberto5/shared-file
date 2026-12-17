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
            static public item Make(string type, MyFixedPoint amount)
            {
                if (type != null && type.IndexOf('/') >= 0)
                    return new item(MyItemType.Parse(type), amount);

                return MakeFromSubtype(type, amount);
            }
            static public item MakeFromSubtype(string subtype, MyFixedPoint amount)
            {
                if (string.IsNullOrWhiteSpace(subtype))
                    throw new ArgumentException("Item subtype cannot be empty.", nameof(subtype));

                subtype = subtype.Trim();
                string normalized = subtype.ToLowerInvariant();

                if (normalized.EndsWith("ammo", StringComparison.Ordinal)
                    && subtype.Length > "Ammo".Length)
                    return new item(MyItemType.MakeAmmo(subtype), amount);

                switch (normalized)
                {
                    case "steelplate":
                    case "construction":
                    case "interiorplate":
                    case "girder":
                    case "smalltube":
                    case "largetube":
                    case "motor":
                    case "display":
                    case "bulletproofglass":
                    case "computer":
                    case "reactor":
                    case "thrust":
                    case "gravitygenerator":
                    case "medical":
                    case "radiocommunication":
                    case "detector":
                    case "explosives":
                    case "solarcell":
                    case "powercell":
                    case "superconductor":
                    case "canvas":
                        return new item(MyItemType.MakeComponent(subtype), amount);

                    case "nato_25x184mm":
                    case "nato_5p56x45mm":
                    case "missile200mm":
                    case "autocannonclip":
                        return new item(MyItemType.MakeAmmo(subtype), amount);

                    case "handdrill":
                    case "handdrill2":
                    case "handdrill3":
                    case "handdrill4":
                    case "anglegrinder":
                    case "anglegrinder2":
                    case "anglegrinder3":
                    case "anglegrinder4":
                    case "welder":
                    case "welder2":
                    case "welder3":
                    case "welder4":
                    case "automaticrifle":
                    case "semiautopistol":
                    case "fullautopistol":
                    case "elitepistol":
                    case "rapidfireautomaticrifle":
                    case "preciseautomaticrifle":
                    case "ultimateautomaticrifle":
                    case "basichandheldlauncher":
                    case "advancedhandheldlauncher":
                    case "elitehandheldlauncher":
                        return new item(MyItemType.MakeTool(subtype), amount);
                }

                if (normalized.EndsWith("ingot", StringComparison.Ordinal)
                    && subtype.Length > "Ingot".Length)
                    return new item(
                        MyItemType.MakeIngot(subtype.Substring(0, subtype.Length - "Ingot".Length)),
                        amount);

                if (normalized.EndsWith("ore", StringComparison.Ordinal)
                    && subtype.Length > "Ore".Length)
                    return new item(
                        MyItemType.MakeOre(subtype.Substring(0, subtype.Length - "Ore".Length)),
                        amount);

                throw new ArgumentException(
                    "Cannot infer the item category from subtype '" + subtype
                    + "'. Use a known component, ammo, or tool/weapon name, an Ingot/Ore suffix, "
                    + "or Make with a full TypeId/SubtypeId.",
                    nameof(subtype));
            }
            public override string ToString()
            {
                return $"{Type.SubtypeId} : {Amount}";
            }
            public static item operator +(item left, item right)
            {
                EnsureSameType(left, right);
                return new item(left.Type, left.Amount + right.Amount);
            }

            public static item operator -(item left, item right)
            {
                EnsureSameType(left, right);
                return new item(left.Type, left.Amount - right.Amount);
            }
            public override bool Equals(object obj)
            {
                if (obj != null || obj is item)
                    return this.Type.Equals((obj as item).Type);
                else return false;
            }
            private static void EnsureSameType(item left, item right)
            {
                if (left == null)
                    throw new ArgumentNullException(nameof(left));

                if (right == null)
                    throw new ArgumentNullException(nameof(right));

                if (left.Type != right.Type)
                    throw new ArgumentException("Cannot combine items of different types.");
            }
            public item Copy()
            {
                return new item(this.Type, this.Amount);
            }
        }
    }
}