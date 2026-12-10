nel file di progetto .csproj, modifica questa parte per risolvere il problema di doctor c#

```
<PackageReference Include="Mal.Mdk2.References" Version="2.2.9">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets> build;</IncludeAssets>
    </PackageReference>
```

aggiungere nella funzione program 

```
mEcho = Echo;
            MyGTS = GridTerminalSystem;
            Log.Echo = true;
            Log.blink = true;
            LogItem.dim = 20;
            const string prefix="[Sos]";
            List<IMyTerminalBlock> debugBlocks = new List<IMyTerminalBlock>();
            MyGTS.GetBlocksOfType(debugBlocks, block =>
                block.CustomName.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0);
            L = new Log(debugBlocks);
```

variabili globali

```
static System.Action<String> mEcho;  // A pointer to the Echo method
        static IMyGridTerminalSystem MyGTS;  // A pointer to the grid terminal system
        public List<item> cargoItems = new List<item>();
        static Log L;

```