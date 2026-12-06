// <mdk sortorder="14" />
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
        public class Rotor
        {
            private String name;
            private List<RotorHandler> obj = new List<RotorHandler>();
            public int a
            {
                get
                {
                    return this.obj[this.main].a;
                }
            }
            private float _v;
            public float v
            {
                get { return _v; }
                set
                {
                    _v = value;
                    for (int i = 0; i < this.obj.Count; i++)
                        this.obj[i].v = value;
                }
            }
            public static bool debugMode = false;
            private int main = 0;
            //                                                             ------------constructor----------------
            public bool LockRotorAfterMovement
            {
                get
                {
                    return this.obj[this.main].LockRotorAfterMovement;
                }
                set
                {
                    for (int i = 0; i < this.obj.Count; i++)
                        this.obj[i].LockRotorAfterMovement = value;
                }
            }
            public Rotor(String name, int min = -361, int max = 361,bool acceptNull = false)
            {
                this.name = name;
                IMyMotorStator temp = (IMyMotorStator)MyGTS.GetBlockWithName(name);
                if (temp == null)
                {
                    List<IMyTerminalBlock> tempList = getBlocks(name);
                    if (tempList == null) {
                        if (!acceptNull) {
                            throw new System.InvalidOperationException("'" + name + "' not found");
                        } else {
                            return;
                        }
                    }
                    for (int i = 0; i < tempList.Count; i++)
                    {
                        IMyMotorStator r = tempList[i] as IMyMotorStator;
                        MyIni ini = getINI(r);
                        if (ini != null && ini.Get("Rotor", "main").ToBoolean(false)) this.main = i;
                        this.obj.Add(new RotorHandler(r, min, max, ini));
                    }
                    this.v = this.obj[this.main].v;
                }
                else
                {
                    this.obj.Add(new RotorHandler(temp, min, max, getINI(temp)));
                    this.v = this.obj[0].v;
                }
                if (Rotor.debugMode) {
                    L.Print("'" + this.name + "' a='" + this.a + "'");
                    L.Print(min + " -> " + max);
                }
            }
            public static Rotor createOrNull(String name, int min = -361, int max = 361)
            {
                Rotor rotor = new Rotor(name, min, max, acceptNull: true);
                return rotor.obj.Count == 0 ? null : rotor;
            }
            //public float RPMtoRadS(float RPM) => (float)(RPM/60*2*Math.PI);
            public void on(float v)
            {
                this.v = v;
                for (int i = 0; i < this.obj.Count; i++)
                {
                    this.obj[i].on(v);
                }
                if (Rotor.debugMode) L.Print(this.name + " at V=" + v + "RPM");
            }
            public void on()
            {
                this.on(this.v);
            }
            public void off()
            {
                for (int i = 0; i < this.obj.Count; i++)
                {
                    this.obj[i].off();
                }
                if (Rotor.debugMode) L.Print("'" + this.name + "' off");
            }
            // angle 0-> 360
            //**************************************************************go ***********************************
            public bool go(int angle)
            {
                bool b = true;
                for (int i = 0; i < this.obj.Count; i++)
                {
                    b = this.obj[i].go(angle) && b;
                }
                if (Rotor.debugMode) L.Print(this.name + " go to " + angle);
                return b;
            }
        }
        //************************************************************* rotor handler *****************************************************
        class RotorHandler
        {
            private IMyMotorStator obj;
            public bool reverse = false;
            public int a
            {
                get
                {
                    int a = 0;
                    if (this.reverse) a = 360 - this.angle;
                    else a = this.angle;
                    a %= 360;
                    return a;
                }
            }
            public int angle
            {//true angle
                get
                {
                    int a = (int)Math.Round(this.obj.Angle * 180 / Math.PI);
                    a += this.shift;
                    while (a < 0)
                        a += 360;
                    while (a >= 360)
                    {
                        a -= 360;
                    }
                    return a;
                }
            }
            public float v = 0;
            public readonly float max;
            public readonly float min;
            public int shift = 0;
            public bool locked
            {
                get
                {
                    return this.obj.RotorLock;
                }
            }
            public bool LockRotorAfterMovement = false;
            //private Random rnd = new Random();
            public RotorHandler(IMyMotorStator r, float min = -361, float max = 361, MyIni ini = null)
            {
                this.obj = r;
                this.reverse = ini != null && ini.Get("Rotor", "reverse").ToBoolean(false);
                if (ini != null)
                {
                    string shiftText = ini.Get("Rotor", "shift").ToString().Trim();
                    this.LockRotorAfterMovement = ini.Get("Rotor", "LockRotorAfterMovement").ToBoolean(false);
                    if (!string.IsNullOrEmpty(shiftText) && !int.TryParse(shiftText, out this.shift))
                    {
                        L.Error("Invalid Rotor shift on '" + r.CustomName + "': " + shiftText);
                    }
                }
                if (this.reverse)
                {
                    this.obj.UpperLimitDeg = -min;
                    this.obj.LowerLimitDeg = -max;
                    this.min = -max;
                    this.max = -min;
                }
                else
                {
                    this.obj.UpperLimitDeg = max;
                    this.obj.LowerLimitDeg = min;
                    this.min = min;
                    this.max = max;
                }
                if (this.reverse) v = -r.TargetVelocityRPM;
                else v = r.TargetVelocityRPM;
            }
            public void on()
            {
                this.on(this.obj.TargetVelocityRPM);
            }
            public void on(float v)
            {
                this.obj.Enabled = true;
                if (this.locked) this.obj.RotorLock = false;
                if (this.reverse) this.obj.TargetVelocityRPM = -v;
                else this.obj.TargetVelocityRPM = v;
                this.v = v;
            }
            public void off()
            {
                this.obj.Enabled = false;
                if (this.LockRotorAfterMovement) this.obj.RotorLock = true;
            }
            //inutile?
            public void rotorLock() {
                this.obj.RotorLock = true;
            }
            // angle 0-> 360
            //**************************************************************go ***********************************
            /**
            * Calculate the error between two angles, taking into account the circular nature of angles.
            * @param a The current angle in degrees.
            * @param t The target angle in degrees.
            * @return The smallest difference between the two angles, in degrees.
            */
            private float error(float a, float t)
            {
                while (a < 0)
                    a += 360;
                while (a >= 360)
                    a -= 360;
                while (t < 0)
                    t += 360;
                while (t >= 360)
                    t -= 360;
                float e, e2, a2 = a, t2 = t;
                if (a2 > 180) a2 -= 360;
                if (t2 > 180) t2 -= 360;
                e2 = t2 - a2;
                e = t - a;
                return Math.Abs(e2) < Math.Abs(e) ? e2 : e; // min beetwin e2 e
            }
            public bool go(int angle)
            {
                //correct the target if rotor is reverse
                if (this.reverse) angle = 360 - angle;
                angle += this.shift;
                //filtering
                while (angle < 0)
                    angle += 360;
                while (angle >= 360)
                    angle -= 360;
                // calc error
                float e = this.error(this.angle, angle);
                if (this.min != -361)
                { //limit is set
                    float e2 = this.error(this.angle, this.min);// muvement for go to limit
                    if (((e2 > e) && (e2 <= 0) && (e < 0)) || ((e2 > 0) && (e > 0) && (e2 < e)))
                    { // same direction of error!!!!
                        L.Error("same direction off min lim!! min " + this.min + " a " + this.angle);
                        e = -e;
                    }
                }
                if (this.max != 361)
                { //limit is set
                    float e2 = this.error(this.angle, this.max);// muvement for go to limit
                    if (((e2 < 0) && (e < 0) && (e2 > e)) || ((e2 >= 0) && (e > 0) && (e2 < e)))
                    { // same direction of error!!!!
                        L.Error("same direction off min lim!! max " + this.max + " a " + this.angle);
                        e = -e;
                    }
                }

                float v = Math.Abs(this.v);
                if (v > 2)// if angle is small reduce speed
                {
                    if ((e < 40) && (e > -40)) v = 2;
                }
                if (e > 0)
                {
                    this.on(v);
                    this.obj.RotateToAngle(MyRotationDirection.CW, angle, v);
                }
                if (e < 0)
                {
                    if (angle > 180) angle -= 360;
                    this.on(v);
                    this.obj.RotateToAngle(MyRotationDirection.CCW, angle, v);
                }
                if (e == 0)
                {
                    this.off(); 
                    this.obj.UpperLimitDeg = this.max;
                    this.obj.LowerLimitDeg = this.min;
                }
                return e == 0;
            }
        }
    }
}