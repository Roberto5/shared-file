// <mdk sortorder="99" />
using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;

namespace IngameScript
{
    public partial class Program
    {   
        /**
            * Retrieves a list of terminal blocks that belong to a specified block group.
            * @param name The name of the block group to retrieve blocks from.
            * @return A list of terminal blocks in the specified group, or null if the group is not found.
            */
        static List<IMyTerminalBlock> getBlocks(string name)
        {
            IMyBlockGroup group = MyGTS.GetBlockGroupWithName(name);
            if (group == null)
            {
                L.Error("group '" + name + "' not found!");
                return null;
            }

            List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
            group.GetBlocks(blocks);
            return blocks;
        }
        /**
            * Retrieves a list of terminal blocks that belong to a specified grid.
            * @param gridId The entity ID of the grid to retrieve blocks from.
            * @return A list of terminal blocks in the specified grid.
            */
        static List<IMyTerminalBlock> getGridTerminalBlocks(long gridId)
        {
            List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
            if (gridId != 0) MyGTS.GetBlocksOfType(blocks, block => block.CubeGrid.EntityId == gridId);
            return blocks;
        }
    }
}
