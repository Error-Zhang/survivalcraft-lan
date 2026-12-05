namespace Game {
    /// <summary>Indices resolved against the active world鈥檚 block table.</summary>
    public static class BuiltInBlocks {
        internal const string AirId = "air";
        public const int Air = 0;

        public static int AdjustableDelayGate { get; private set; }
        public static int AnalogToDigitalConverter { get; private set; }
        public static int AndGate { get; private set; }
        public static int Arrow { get; private set; }
        public static int Basalt { get; private set; }
        public static int BasaltSlab { get; private set; }
        public static int BasaltStairs { get; private set; }
        public static int Battery { get; private set; }
        public static int Bedrock { get; private set; }
        public static int BirchLeaves { get; private set; }
        public static int BirchWood { get; private set; }
        public static int Boat { get; private set; }
        public static int Bow { get; private set; }
        public static int Button { get; private set; }
        public static int Cactus { get; private set; }
        public static int Cairn { get; private set; }
        public static int Campfire { get; private set; }
        public static int Carpet { get; private set; }
        public static int CellDoor { get; private set; }
        public static int CellTrapdoor { get; private set; }
        public static int Chest { get; private set; }
        public static int ChristmasTree { get; private set; }
        public static int Clay { get; private set; }
        public static int Clothing { get; private set; }
        public static int Coal { get; private set; }
        public static int CoalChunk { get; private set; }
        public static int CoalOre { get; private set; }
        public static int CopperIngot { get; private set; }
        public static int CopperOre { get; private set; }
        public static int CopperRake { get; private set; }
        public static int Cotton { get; private set; }
        public static int CottonWad { get; private set; }
        public static int Counter { get; private set; }
        public static int CraftingTable { get; private set; }
        public static int Crossbow { get; private set; }
        public static int DelayGate { get; private set; }
        public static int Detonator { get; private set; }
        public static int DiamondAxe { get; private set; }
        public static int DiamondChunk { get; private set; }
        public static int DiamondMachete { get; private set; }
        public static int DiamondOre { get; private set; }
        public static int DiamondPickaxe { get; private set; }
        public static int DiamondRake { get; private set; }
        public static int DiamondShovel { get; private set; }
        public static int DiamondSpear { get; private set; }
        public static int DigitalToAnalogConverter { get; private set; }
        public static int Dirt { get; private set; }
        public static int Dispenser { get; private set; }
        public static int DryBush { get; private set; }
        public static int Egg { get; private set; }
        public static int EmptyBucket { get; private set; }
        public static int Experience { get; private set; }
        public static int FallenLeaves { get; private set; }
        public static int Fire { get; private set; }
        public static int Fireworks { get; private set; }
        public static int FourLed { get; private set; }
        public static int FramedGlass { get; private set; }
        public static int Fur { get; private set; }
        public static int Furnace { get; private set; }
        public static int Furniture { get; private set; }
        public static int GermaniumOre { get; private set; }
        public static int Glass { get; private set; }
        public static int Granite { get; private set; }
        public static int Grass { get; private set; }
        public static int GrassTrap { get; private set; }
        public static int Gravel { get; private set; }
        public static int Gravestone { get; private set; }
        public static int Gunpowder { get; private set; }
        public static int Hygrometer { get; private set; }
        public static int Ice { get; private set; }
        public static int IncendiaryBomb { get; private set; }
        public static int IronAttachedSign { get; private set; }
        public static int IronAxe { get; private set; }
        public static int IronDoor { get; private set; }
        public static int IronFenceGate { get; private set; }
        public static int IronIngot { get; private set; }
        public static int IronLadder { get; private set; }
        public static int IronMachete { get; private set; }
        public static int IronOre { get; private set; }
        public static int IronPickaxe { get; private set; }
        public static int IronPostedSign { get; private set; }
        public static int IronRake { get; private set; }
        public static int IronShovel { get; private set; }
        public static int IronSpear { get; private set; }
        public static int Ivy { get; private set; }
        public static int JackOLantern { get; private set; }
        public static int Kelp { get; private set; }
        public static int LargeDryBush { get; private set; }
        public static int LargeGunpowderKeg { get; private set; }
        public static int LargeIncendiaryKeg { get; private set; }
        public static int Leather { get; private set; }
        public static int Led { get; private set; }
        public static int Lightbulb { get; private set; }
        public static int Limestone { get; private set; }
        public static int LitFurnace { get; private set; }
        public static int Magma { get; private set; }
        public static int MagmaBucket { get; private set; }
        public static int Magnet { get; private set; }
        public static int MalachiteChunk { get; private set; }
        public static int Match { get; private set; }
        public static int MediumGunpowderKeg { get; private set; }
        public static int MediumIncendiaryKeg { get; private set; }
        public static int MemoryBank { get; private set; }
        public static int MilkBucket { get; private set; }
        public static int MimosaLeaves { get; private set; }
        public static int MimosaWood { get; private set; }
        public static int MotionDetector { get; private set; }
        public static int MulticoloredLed { get; private set; }
        public static int Musket { get; private set; }
        public static int NandGate { get; private set; }
        public static int NorGate { get; private set; }
        public static int NotGate { get; private set; }
        public static int OakLeaves { get; private set; }
        public static int OakWood { get; private set; }
        public static int OneLed { get; private set; }
        public static int OrGate { get; private set; }
        public static int PaintBucket { get; private set; }
        public static int PaintStripperBucket { get; private set; }
        public static int Photodiode { get; private set; }
        public static int Piston { get; private set; }
        public static int PistonHead { get; private set; }
        public static int Planks { get; private set; }
        public static int PoplarLeaves { get; private set; }
        public static int PoplarWood { get; private set; }
        public static int PressurePlate { get; private set; }
        public static int Pumpkin { get; private set; }
        public static int PumpkinSoupBucket { get; private set; }
        public static int PurpleFlower { get; private set; }
        public static int RandomGenerator { get; private set; }
        public static int RawMeat { get; private set; }
        public static int RealTimeClock { get; private set; }
        public static int RedFlower { get; private set; }
        public static int RottenEgg { get; private set; }
        public static int RottenMilkBucket { get; private set; }
        public static int RottenPumpkin { get; private set; }
        public static int RottenPumpkinSoupBucket { get; private set; }
        public static int Rye { get; private set; }
        public static int Saddle { get; private set; }
        public static int SaltpeterChunk { get; private set; }
        public static int SaltpeterOre { get; private set; }
        public static int Sand { get; private set; }
        public static int Sandstone { get; private set; }
        public static int SandstoneSlab { get; private set; }
        public static int SandstoneStairs { get; private set; }
        public static int Sapling { get; private set; }
        public static int SeaUrchin { get; private set; }
        public static int Seagrass { get; private set; }
        public static int Seeds { get; private set; }
        public static int SevenSegmentDisplay { get; private set; }
        public static int Shadow { get; private set; }
        public static int SmallGunpowderKeg { get; private set; }
        public static int SmallIncendiaryKeg { get; private set; }
        public static int Snow { get; private set; }
        public static int Snowball { get; private set; }
        public static int Soil { get; private set; }
        public static int SoundGenerator { get; private set; }
        public static int SpikedPlank { get; private set; }
        public static int SpruceLeaves { get; private set; }
        public static int SpruceWood { get; private set; }
        public static int SrLatch { get; private set; }
        public static int Starfish { get; private set; }
        public static int Stick { get; private set; }
        public static int StoneChunk { get; private set; }
        public static int StoneSlab { get; private set; }
        public static int StoneStairs { get; private set; }
        public static int SulphurChunk { get; private set; }
        public static int SulphurOre { get; private set; }
        public static int Switch { get; private set; }
        public static int TallGrass { get; private set; }
        public static int TallSpruceLeaves { get; private set; }
        public static int Target { get; private set; }
        public static int Thermometer { get; private set; }
        public static int Torch { get; private set; }
        public static int TreasureGenerator { get; private set; }
        public static int TruthTableCircuit { get; private set; }
        public static int Water { get; private set; }
        public static int WaterBucket { get; private set; }
        public static int Whistle { get; private set; }
        public static int WhiteFlower { get; private set; }
        public static int WickerLamp { get; private set; }
        public static int Window { get; private set; }
        public static int Wire { get; private set; }
        public static int WireThroughBricks { get; private set; }
        public static int WireThroughCobblestone { get; private set; }
        public static int WireThroughPlanks { get; private set; }
        public static int WireThroughSemiconductor { get; private set; }
        public static int WireThroughStone { get; private set; }
        public static int WoodenAttachedSign { get; private set; }
        public static int WoodenClub { get; private set; }
        public static int WoodenDoor { get; private set; }
        public static int WoodenFenceGate { get; private set; }
        public static int WoodenLadder { get; private set; }
        public static int WoodenPostedSign { get; private set; }
        public static int WoodenRake { get; private set; }
        public static int WoodenTrapdoor { get; private set; }
        public static int XorGate { get; private set; }

        internal static void Bind(IReadOnlyDictionary<string, int> indices) {
            AdjustableDelayGate = indices["adjustable_delay_gate"];
            AnalogToDigitalConverter = indices["analog_to_digital_converter"];
            AndGate = indices["and_gate"];
            Arrow = indices["arrow"];
            Basalt = indices["basalt"];
            BasaltSlab = indices["basalt_slab"];
            BasaltStairs = indices["basalt_stairs"];
            Battery = indices["battery"];
            Bedrock = indices["bedrock"];
            BirchLeaves = indices["birch_leaves"];
            BirchWood = indices["birch_wood"];
            Boat = indices["boat"];
            Bow = indices["bow"];
            Button = indices["button"];
            Cactus = indices["cactus"];
            Cairn = indices["cairn"];
            Campfire = indices["campfire"];
            Carpet = indices["carpet"];
            CellDoor = indices["cell_door"];
            CellTrapdoor = indices["cell_trapdoor"];
            Chest = indices["chest"];
            ChristmasTree = indices["christmas_tree"];
            Clay = indices["clay"];
            Clothing = indices["clothing"];
            Coal = indices["coal"];
            CoalChunk = indices["coal_chunk"];
            CoalOre = indices["coal_ore"];
            CopperIngot = indices["copper_ingot"];
            CopperOre = indices["copper_ore"];
            CopperRake = indices["copper_rake"];
            Cotton = indices["cotton"];
            CottonWad = indices["cotton_wad"];
            Counter = indices["counter"];
            CraftingTable = indices["crafting_table"];
            Crossbow = indices["crossbow"];
            DelayGate = indices["delay_gate"];
            Detonator = indices["detonator"];
            DiamondAxe = indices["diamond_axe"];
            DiamondChunk = indices["diamond_chunk"];
            DiamondMachete = indices["diamond_machete"];
            DiamondOre = indices["diamond_ore"];
            DiamondPickaxe = indices["diamond_pickaxe"];
            DiamondRake = indices["diamond_rake"];
            DiamondShovel = indices["diamond_shovel"];
            DiamondSpear = indices["diamond_spear"];
            DigitalToAnalogConverter = indices["digital_to_analog_converter"];
            Dirt = indices["dirt"];
            Dispenser = indices["dispenser"];
            DryBush = indices["dry_bush"];
            Egg = indices["egg"];
            EmptyBucket = indices["empty_bucket"];
            Experience = indices["experience"];
            FallenLeaves = indices["fallen_leaves"];
            Fire = indices["fire"];
            Fireworks = indices["fireworks"];
            FourLed = indices["four_led"];
            FramedGlass = indices["framed_glass"];
            Fur = indices["fur"];
            Furnace = indices["furnace"];
            Furniture = indices["furniture"];
            GermaniumOre = indices["germanium_ore"];
            Glass = indices["glass"];
            Granite = indices["granite"];
            Grass = indices["grass"];
            GrassTrap = indices["grass_trap"];
            Gravel = indices["gravel"];
            Gravestone = indices["gravestone"];
            Gunpowder = indices["gunpowder"];
            Hygrometer = indices["hygrometer"];
            Ice = indices["ice"];
            IncendiaryBomb = indices["incendiary_bomb"];
            IronAttachedSign = indices["iron_attached_sign"];
            IronAxe = indices["iron_axe"];
            IronDoor = indices["iron_door"];
            IronFenceGate = indices["iron_fence_gate"];
            IronIngot = indices["iron_ingot"];
            IronLadder = indices["iron_ladder"];
            IronMachete = indices["iron_machete"];
            IronOre = indices["iron_ore"];
            IronPickaxe = indices["iron_pickaxe"];
            IronPostedSign = indices["iron_posted_sign"];
            IronRake = indices["iron_rake"];
            IronShovel = indices["iron_shovel"];
            IronSpear = indices["iron_spear"];
            Ivy = indices["ivy"];
            JackOLantern = indices["jack_o_lantern"];
            Kelp = indices["kelp"];
            LargeDryBush = indices["large_dry_bush"];
            LargeGunpowderKeg = indices["large_gunpowder_keg"];
            LargeIncendiaryKeg = indices["large_incendiary_keg"];
            Leather = indices["leather"];
            Led = indices["led"];
            Lightbulb = indices["lightbulb"];
            Limestone = indices["limestone"];
            LitFurnace = indices["lit_furnace"];
            Magma = indices["magma"];
            MagmaBucket = indices["magma_bucket"];
            Magnet = indices["magnet"];
            MalachiteChunk = indices["malachite_chunk"];
            Match = indices["match"];
            MediumGunpowderKeg = indices["medium_gunpowder_keg"];
            MediumIncendiaryKeg = indices["medium_incendiary_keg"];
            MemoryBank = indices["memory_bank"];
            MilkBucket = indices["milk_bucket"];
            MimosaLeaves = indices["mimosa_leaves"];
            MimosaWood = indices["mimosa_wood"];
            MotionDetector = indices["motion_detector"];
            MulticoloredLed = indices["multicolored_led"];
            Musket = indices["musket"];
            NandGate = indices["nand_gate"];
            NorGate = indices["nor_gate"];
            NotGate = indices["not_gate"];
            OakLeaves = indices["oak_leaves"];
            OakWood = indices["oak_wood"];
            OneLed = indices["one_led"];
            OrGate = indices["or_gate"];
            PaintBucket = indices["paint_bucket"];
            PaintStripperBucket = indices["paint_stripper_bucket"];
            Photodiode = indices["photodiode"];
            Piston = indices["piston"];
            PistonHead = indices["piston_head"];
            Planks = indices["planks"];
            PoplarLeaves = indices["poplar_leaves"];
            PoplarWood = indices["poplar_wood"];
            PressurePlate = indices["pressure_plate"];
            Pumpkin = indices["pumpkin"];
            PumpkinSoupBucket = indices["pumpkin_soup_bucket"];
            PurpleFlower = indices["purple_flower"];
            RandomGenerator = indices["random_generator"];
            RawMeat = indices["raw_meat"];
            RealTimeClock = indices["real_time_clock"];
            RedFlower = indices["red_flower"];
            RottenEgg = indices["rotten_egg"];
            RottenMilkBucket = indices["rotten_milk_bucket"];
            RottenPumpkin = indices["rotten_pumpkin"];
            RottenPumpkinSoupBucket = indices["rotten_pumpkin_soup_bucket"];
            Rye = indices["rye"];
            Saddle = indices["saddle"];
            SaltpeterChunk = indices["saltpeter_chunk"];
            SaltpeterOre = indices["saltpeter_ore"];
            Sand = indices["sand"];
            Sandstone = indices["sandstone"];
            SandstoneSlab = indices["sandstone_slab"];
            SandstoneStairs = indices["sandstone_stairs"];
            Sapling = indices["sapling"];
            SeaUrchin = indices["sea_urchin"];
            Seagrass = indices["seagrass"];
            Seeds = indices["seeds"];
            SevenSegmentDisplay = indices["seven_segment_display"];
            Shadow = indices["shadow"];
            SmallGunpowderKeg = indices["small_gunpowder_keg"];
            SmallIncendiaryKeg = indices["small_incendiary_keg"];
            Snow = indices["snow"];
            Snowball = indices["snowball"];
            Soil = indices["soil"];
            SoundGenerator = indices["sound_generator"];
            SpikedPlank = indices["spiked_plank"];
            SpruceLeaves = indices["spruce_leaves"];
            SpruceWood = indices["spruce_wood"];
            SrLatch = indices["sr_latch"];
            Starfish = indices["starfish"];
            Stick = indices["stick"];
            StoneChunk = indices["stone_chunk"];
            StoneSlab = indices["stone_slab"];
            StoneStairs = indices["stone_stairs"];
            SulphurChunk = indices["sulphur_chunk"];
            SulphurOre = indices["sulphur_ore"];
            Switch = indices["switch"];
            TallGrass = indices["tall_grass"];
            TallSpruceLeaves = indices["tall_spruce_leaves"];
            Target = indices["target"];
            Thermometer = indices["thermometer"];
            Torch = indices["torch"];
            TreasureGenerator = indices["treasure_generator"];
            TruthTableCircuit = indices["truth_table_circuit"];
            Water = indices["water"];
            WaterBucket = indices["water_bucket"];
            Whistle = indices["whistle"];
            WhiteFlower = indices["white_flower"];
            WickerLamp = indices["wicker_lamp"];
            Window = indices["window"];
            Wire = indices["wire"];
            WireThroughBricks = indices["wire_through_bricks"];
            WireThroughCobblestone = indices["wire_through_cobblestone"];
            WireThroughPlanks = indices["wire_through_planks"];
            WireThroughSemiconductor = indices["wire_through_semiconductor"];
            WireThroughStone = indices["wire_through_stone"];
            WoodenAttachedSign = indices["wooden_attached_sign"];
            WoodenClub = indices["wooden_club"];
            WoodenDoor = indices["wooden_door"];
            WoodenFenceGate = indices["wooden_fence_gate"];
            WoodenLadder = indices["wooden_ladder"];
            WoodenPostedSign = indices["wooden_posted_sign"];
            WoodenRake = indices["wooden_rake"];
            WoodenTrapdoor = indices["wooden_trapdoor"];
            XorGate = indices["xor_gate"];
        }
    }
}
