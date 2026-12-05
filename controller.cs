class Controller {
    public float V = 1;
    private List<int> initDisplay = new List<int>();
    private IMyShipController obj;
    public int debugMode = -1;
    public bool underControll {
        get { return this.obj.IsUnderControl; }
    }
    public Controller(String name, bool DisableCockpit = true)
    {
        this.obj = (IMyShipController)MyGTS.GetBlockWithName(name);
        if (this.obj == null) mEcho("'" + name + "' not found");
        else
        {
            this.obj.ControlWheels = !DisableCockpit;
            this.obj.ControlThrusters = !DisableCockpit;
            ITerminalProperty prop = this.obj.GetProperty("ControlGyros");
            if (prop.AsBool().GetValue(this.obj) == DisableCockpit)
            {
                this.obj.ApplyAction("ControlGyros");
            }
        }
    }

    /*
                * linear axes
                * WS
                * AD
                * SpaceC
                * rotation
                * mouse x -> x
                * mouse y -> y
                * QE
            */
    public float controll(String Axes)
    {
        float v = 0;
        switch (Axes)
        {
            case "AD": v = this.obj.MoveIndicator.X * this.V; break;
            case "SpaceC": v = this.obj.MoveIndicator.Y * this.V; break;
            case "WS": v = -this.obj.MoveIndicator.Z * this.V; break;
            case "x": v = -this.obj.RotationIndicator.Y * this.V; break;
            case "y": v = this.obj.RotationIndicator.X * this.V; break;
            case "QE": v = this.obj.RollIndicator * this.V; break;
        }
        this.log("axis " + Axes + " at v " + v);
        return v;
    }
    public void log(String text, int display = -1, bool append = true)
    {
        if (display < 0) display = this.debugMode;
        if (display >= 0)
        {
            bool f = false;
            for (int i = 0; i < this.initDisplay.Count && !f; i++)
                f = this.initDisplay[i] == display;
            if (!f)
            {
                append = false;
                this.initDisplay.Add(display);
            }
            (this.obj as IMyTextSurfaceProvider).GetSurface(display).WriteText(text + "\n", append);
            (this.obj as IMyTextSurfaceProvider).GetSurface(display).ContentType = ContentType.TEXT_AND_IMAGE;
        }
    }
}