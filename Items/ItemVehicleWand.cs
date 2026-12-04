using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BlockyVehicleLib.Blocks;
using Vintagestory;
using BlockyVehicleLib.Entities;
using BlockyVehicleLib.Network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.Common;
using Vintagestory.GameContent;
using Vintagestory.Server;

#nullable disable

namespace BlockyVehicleLib.Items;

public class ItemVehicleWand : Item
{
    private IClientNetworkChannel clientChannel;
    private IServerNetworkChannel serverChannel;
    public int DimensionIndex = -1;
    private EntityChunky entity = null;
    private Vec3d pos;
    private EntityPlayer playerEntity;
    private IPlayer player;
    
    private BlockyVehicleLibModSystem modSystem;
    private ModSystemBlockConstruction bco;
    public BlockPos startPos = null;
    public BlockPos endPos = null;
    public EnumVehicleMode mode = EnumVehicleMode.Debug;

    public override void OnLoaded(ICoreAPI coreApi)
    {
        api = coreApi;
        bco = api.ModLoader.GetModSystem<ModSystemBlockConstruction>();
        if (api is ICoreClientAPI)
        {
            clientChannel = ((ICoreClientAPI)api).Network.GetChannel("VehicleNetworkApi")
                .RegisterMessageType<DimensionIndexRequest>()
                .RegisterMessageType<DimensionSpawnRequest>();
        }
        if (api is ICoreServerAPI)
        {
            modSystem = ((ICoreServerAPI)api).ModLoader.GetModSystem<BlockyVehicleLibModSystem>();
            serverChannel = ((ICoreServerAPI)api).Network.GetChannel("VehicleNetworkApi")
                .RegisterMessageType<DimensionIndexRequest>()
                .RegisterMessageType<DimensionSpawnRequest>()
                .SetMessageHandler<DimensionIndexRequest>(modSystem.OnDimensionIndexRequest)
                .SetMessageHandler<DimensionSpawnRequest>(modSystem.OnDimensionSpawnRequest);
        }
        
        base.OnLoaded(coreApi);
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
    {
        return base.GetHeldInteractionHelp(inSlot);
    }

    public override void OnHeldInteractStart(
        ItemSlot slot,
        EntityAgent byEntity,
        BlockSelection blockSel,
        EntitySelection entitySel,
        bool firstEvent,
        ref EnumHandHandling handHandling)
    {
        playerEntity = (EntityPlayer)byEntity;
        player = playerEntity.World.PlayerByUid(playerEntity.PlayerUID);

        
        if (handHandling == EnumHandHandling.PreventDefault)
            return;
        if (blockSel == null)
        {
            return;
        }
        if (byEntity.World.Side == EnumAppSide.Client)
        {
            handHandling = EnumHandHandling.PreventDefaultAction;
        }
        


        if (!(playerEntity).World.Claims.TryAccess(player, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak))
            return;
        IBlockAccessor blockAccessor = playerEntity.World.BlockAccessor;

        
        if (byEntity.Controls.Sneak)
        {
            AssetLocation assetLocation = new AssetLocation(Code.Domain, CodeEndWithoutParts(1));

            EntityProperties entityType = byEntity.World.GetEntityType(assetLocation);
            if (entityType == null)
            {
                ((Entity)byEntity).World.Logger.Error(
                    "ItemVehicleWand: No such entity - vehicle");
            }
            else
            {
                pos = new Vec3d(
                    (double)(blockSel.Position.X + (blockSel.DidOffset ? 0 : blockSel.Face.Normali.X)) + 0.5,
                    (double)(blockSel.Position.Y + (blockSel.DidOffset ? 0 : blockSel.Face.Normali.Y)),
                    (double)(blockSel.Position.Z + (blockSel.DidOffset ? 0 : blockSel.Face.Normali.Z)) + 0.5);
                
                if (bco != null && bco.IsConstructed(blockSel.Position))
                {
                    mode = EnumVehicleMode.Construction;
                }

                ProcessVehicleSpawnStart(blockSel, mode);

                handHandling = EnumHandHandling.PreventDefault;
                return;
            } 
        }
        else
        {
            if (startPos is null)
            {
                startPos = blockSel.Position;
                handHandling = EnumHandHandling.PreventDefault;
                return;
            }
            endPos = blockSel.Position;
            bco.StrengthenMultiBlocks(startPos, endPos, player, 1);
            startPos = null;
            endPos = null;
            
            handHandling = EnumHandHandling.PreventDefault;
        }
    }

    public async void ProcessVehicleSpawnStart(BlockSelection blockSel, EnumVehicleMode mode)
    {
        if (api is ICoreClientAPI)
        {
            if (DimensionIndex == -1)
            {
                clientChannel.SendPacket(new DimensionIndexRequest() { vehicleWandID = Id});
                await Waiting();
                if (DimensionIndex == -1)
                {
                    api.Logger.Error("Operation time out: DimensionIndex == -1");
                    return;
                }
            }
            clientChannel.SendPacket(new DimensionSpawnRequest() { dimensionIndex = DimensionIndex, pos = pos, blockSel = blockSel, blockId = blockSel.Block.BlockId, mode = mode});
        }
    }

    private async Task Waiting()
    {
        int i = 0;
        while (DimensionIndex == -1 && i < 1000) {
            i++;
            await Task.Delay(1);
        }
    }
}