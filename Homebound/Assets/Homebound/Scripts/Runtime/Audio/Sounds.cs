namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 聲音的 id（聲音表 <see cref="SoundBank"/> 裡每一筆的 id、Generated 資料夾裡的檔名）。程式裡一律用這裡的常數，不要散落字串。
    /// 第一批（DESIGN.md §5 M5 第七批）：通勤和介面。第三輪（2026-12-10）：七種地面的腳步、坐下站起、咖啡廳和餐廳的交談聲、電影院的配樂。
    /// 第四輪（2026-12-10）：五個新去處的環境聲（海邊、百貨、遊樂園、電玩場所、山上的步道）和三種新地面（木棧道、沙、土和落葉）。
    /// 第八批（2026-12-10）：咖啡吧台的聲音（<see cref="Bar"/>）。
    /// 檔案由 Editor 的產生器（Homebound.Editor.Audio.SoundBuilder）合成。
    /// </summary>
    public static class Sounds
    {
        /// <summary>車廂裡行駛的環境聲（10 秒循環，2D）。</summary>
        public const string AmbTrainRun = "amb_train_run";
        /// <summary>停站時車內的低鳴（8 秒循環，2D）。</summary>
        public const string AmbTrainIdle = "amb_train_idle";
        /// <summary>月台的環境聲（12 秒循環，2D）。</summary>
        public const string AmbPlatform = "amb_platform";
        /// <summary>列車滾過（月台上看到的列車；循環，3D，音量和音高跟著速度）。</summary>
        public const string TrainRoll = "train_roll";
        /// <summary>煞車（約 2.5 秒，3D）。</summary>
        public const string TrainBrake = "train_brake";
        /// <summary>發車的馬達（約 5 秒，3D）。</summary>
        public const string TrainDepart = "train_depart";
        /// <summary>開關門的提示音（叮—咚×2，約 1.6 秒；3D，從門上方的喇叭）。</summary>
        public const string DoorChime = "door_chime";
        /// <summary>門打開（3D）。</summary>
        public const string DoorOpen = "door_open";
        /// <summary>門關上（3D）。</summary>
        public const string DoorClose = "door_close";
        /// <summary>快到站的車內提示音（單音兩下；3D，從頭上的喇叭）。</summary>
        public const string CarArrival = "car_arrival";

        // ---- 腳步（十種地面：第三輪七種、第四輪加木棧道、沙、土和落葉；每一種 16 個檔：變化編號 % 4 = 0 左腳跟、1 右腳跟、2 前腳掌、3 收腳。3D，在腳的位置）----

        /// <summary>硬的磁磚、水泥（月台、車站）。</summary>
        public const string StepHard = "step_hard";
        /// <summary>電車的地板（塑膠地墊）。</summary>
        public const string StepTrain = "step_train";
        /// <summary>木地板（咖啡廳、餐廳、他的住處）。</summary>
        public const string StepWood = "step_wood";
        /// <summary>地毯（電影院、水族館的展示廳）。</summary>
        public const string StepCarpet = "step_carpet";
        /// <summary>柏油、人行道（街道）。</summary>
        public const string StepAsphalt = "step_asphalt";
        /// <summary>公園的步道（細碎石）。</summary>
        public const string StepGravel = "step_gravel";
        /// <summary>電梯（鋼板上的塑膠地磚）。</summary>
        public const string StepElevator = "step_elevator";
        /// <summary>木棧道（海邊的步道、展望台、山頂的觀景台：床板底下是空的）。第四輪（2026-12-10）。</summary>
        public const string StepBoardwalk = "step_boardwalk";
        /// <summary>乾的沙（海邊西端的沙地）。</summary>
        public const string StepSand = "step_sand";
        /// <summary>土和落葉（山上的步道）。</summary>
        public const string StepLeaves = "step_leaves";

        /// <summary>坐下：衣服和椅子的輕響（8 個檔：變化編號 % 2 = 0 軟的座位、1 硬的椅子。3D，在座位）。</summary>
        public const string SeatSit = "seat_sit";
        /// <summary>站起來（同上）。</summary>
        public const string SeatStand = "seat_stand";

        // ---- 地點的環境聲（2D 的循環；長的不進版本控制）----

        /// <summary>咖啡廳・近的兩桌的交談聲（47 秒）。</summary>
        public const string AmbCafeChatter = "amb_cafe_chatter";
        /// <summary>咖啡廳・遠的三桌（59 秒）：人越多越大。</summary>
        public const string AmbCafeCrowd = "amb_cafe_crowd";
        /// <summary>咖啡廳沒有人時的底噪（空調、冰箱，16 秒）。</summary>
        public const string AmbCafeRoom = "amb_cafe_room";
        /// <summary>餐廳・近的兩桌（53 秒）。</summary>
        public const string AmbRestaurantChatter = "amb_restaurant_chatter";
        /// <summary>餐廳・遠的四桌（61 秒）。</summary>
        public const string AmbRestaurantCrowd = "amb_restaurant_crowd";
        /// <summary>餐廳沒有人時的底噪（抽油煙機、空調，16 秒）。</summary>
        public const string AmbRestaurantRoom = "amb_restaurant_room";
        /// <summary>水族館的展示廳：水循環的低鳴、隔著玻璃的氣泡（20 秒）。</summary>
        public const string AmbAquarium = "amb_aquarium";

        // ---- 電影院的配樂（三種氣氛 × 左右；64 秒的單聲道循環，3D，銀幕後面）----

        public const string AmbCinemaCalmL = "amb_cinema_calm_l";
        public const string AmbCinemaCalmR = "amb_cinema_calm_r";
        public const string AmbCinemaBrightL = "amb_cinema_bright_l";
        public const string AmbCinemaBrightR = "amb_cinema_bright_r";
        public const string AmbCinemaTenseL = "amb_cinema_tense_l";
        public const string AmbCinemaTenseR = "amb_cinema_tense_r";

        // ---- 第四輪（2026-12-10）：五個新去處（OutingAmbience 放；長的循環不進版本控制）----

        /// <summary>海邊的底（2D，64 秒）：遠處的海連成一片＋耳邊的風。</summary>
        public const string AmbBeachBed = "amb_beach_bed";
        /// <summary>海浪（3D，沿著水邊的西、中、東；81／90／63 秒、9 秒一道浪，和畫面的浪對時間）。</summary>
        public const string AmbBeachWavesW = "amb_beach_waves_w";
        public const string AmbBeachWavesC = "amb_beach_waves_c";
        public const string AmbBeachWavesE = "amb_beach_waves_e";
        /// <summary>背後的黑松林被風吹（3D，西、東；64 秒，和底的風同一條陣風）。</summary>
        public const string AmbBeachPinesW = "amb_beach_pines_w";
        public const string AmbBeachPinesE = "amb_beach_pines_e";
        /// <summary>遠處的海鳥（3D，8 個，很少響）。</summary>
        public const string SfxBeachGull = "sfx_beach_gull";

        /// <summary>遊樂園的人（2D，61 秒；人越多越大）。</summary>
        public const string AmbAmuseCrowd = "amb_amuse_crowd";
        /// <summary>遊樂園的底（2D，64 秒）：城市、遠處的雲霄飛車、攤位的機器、晚風。</summary>
        public const string AmbAmuseBed = "amb_amuse_bed";
        /// <summary>遠處的鞦韆塔放的音樂盒華爾茲（3D，80 秒）。</summary>
        public const string AmbAmuseMusicBox = "amb_amuse_musicbox";
        /// <summary>可麗餅的鐵板（3D，48 秒）。</summary>
        public const string AmbAmuseGriddle = "amb_amuse_griddle";
        /// <summary>摩天輪的驅動（3D，45 秒）。</summary>
        public const string AmbAmuseWheel = "amb_amuse_wheel";
        /// <summary>摩天輪的車廂裡（2D，45 秒；坐上去才有）。</summary>
        public const string AmbAmuseGondola = "amb_amuse_gondola";
        /// <summary>射擊攤的軟木塞槍（3D，6 個）。</summary>
        public const string SfxAmuseCork = "sfx_amuse_cork";

        /// <summary>電玩場所的「牆」（2D，64 秒）。</summary>
        public const string AmbArcadeBed = "amb_arcade_bed";
        /// <summary>夾娃娃機（3D，西排、東排）。</summary>
        public const string AmbArcadeCranesW = "amb_arcade_cranes_w";
        public const string AmbArcadeCranesE = "amb_arcade_cranes_e";
        /// <summary>音樂遊戲機台（3D，西邊兩台、最東邊那台）。</summary>
        public const string AmbArcadeRhythmA = "amb_arcade_rhythm_a";
        public const string AmbArcadeRhythmB = "amb_arcade_rhythm_b";
        /// <summary>拍貼機（3D）。</summary>
        public const string AmbArcadePhoto = "amb_arcade_photo";
        /// <summary>拍貼機的隔間裡（2D，16 秒；進去才有）。</summary>
        public const string AmbArcadeBooth = "amb_arcade_booth";
        /// <summary>投幣、兌幣（3D，6 個）。</summary>
        public const string SfxArcadeCoin = "sfx_arcade_coin";

        /// <summary>百貨的底（2D，61 秒）。</summary>
        public const string AmbDeptBed = "amb_dept_bed";
        /// <summary>賣場的背景音樂（天花板的喇叭；2D，100 秒；環境聲的一部分）。</summary>
        public const string AmbDeptMusic = "amb_dept_music";
        /// <summary>電扶梯（3D，16 秒）。</summary>
        public const string AmbDeptEscalator = "amb_dept_escalator";
        /// <summary>甜點的冷藏展示櫃（3D，12 秒）。</summary>
        public const string AmbDeptFridge = "amb_dept_fridge";

        /// <summary>山上的步道：樹林（2D，64 秒）。</summary>
        public const string AmbHillForest = "amb_hill_forest";
        /// <summary>山頂的觀景台（2D，64 秒；靠近觀景台時交叉淡接過去）。</summary>
        public const string AmbHillLookout = "amb_hill_lookout";
        /// <summary>樹林的鳥（3D，8 個，很少響）。</summary>
        public const string SfxHillBird = "sfx_hill_bird";

        // ---- 第八批（2026-12-10）：咖啡吧台（barsound 合成、barsfx 接上；什麼時候響、怎麼帶動在 Barista/BarAudio.cs）----
        // 全部是音效的群組、3D（在機器上、在手上的東西的位置）、屬於地點。_a／_b 是讓使用者挑的兩個版本（用哪一個在 BarAudioSpec，改一個字就換）。
        // 同一台機器（家族）的幾段用同一個增益合成，聲音表裡的音量也要一樣（EditMode 測試看住）。長度、評估見 tools-barsound/results/sounds.md。

        /// <summary>EK43（手沖的大磨豆機）：開（1.8 秒）、空轉（循環）、磨豆（循環，轉速被豆子拖慢 5%）、最後幾顆（1 秒）、關（3.6 秒）。版本 a 馬達為主、b 碎豆為主。</summary>
        public const string BarEk43StartA = "bar_ek43_start_a";
        public const string BarEk43IdleA = "bar_ek43_idle_a";
        public const string BarEk43GrindA = "bar_ek43_grind_a";
        public const string BarEk43LastA = "bar_ek43_last_a";
        public const string BarEk43StopA = "bar_ek43_stop_a";
        public const string BarEk43StartB = "bar_ek43_start_b";
        public const string BarEk43IdleB = "bar_ek43_idle_b";
        public const string BarEk43GrindB = "bar_ek43_grind_b";
        public const string BarEk43LastB = "bar_ek43_last_b";
        public const string BarEk43StopB = "bar_ek43_stop_b";
        /// <summary>E80S GbW（義式的定量磨豆機）：磨一份（5.2 秒，18 g）、起動（0.6 秒）、磨豆（循環）、到重量停（1 秒）。版本 a 馬達為主、b 碎豆為主。</summary>
        public const string BarE80sDoseA = "bar_e80s_dose_a";
        public const string BarE80sStartA = "bar_e80s_start_a";
        public const string BarE80sGrindA = "bar_e80s_grind_a";
        public const string BarE80sStopA = "bar_e80s_stop_a";
        public const string BarE80sDoseB = "bar_e80s_dose_b";
        public const string BarE80sStartB = "bar_e80s_start_b";
        public const string BarE80sGrindB = "bar_e80s_grind_b";
        public const string BarE80sStopB = "bar_e80s_stop_b";
        /// <summary>手沖注水：2／5／9 g/s 三個循環（照水量交叉淡接），版本 a 落在粉層上、b 比較像水；悶蒸（循環）、水柱落下的那一下、收水。</summary>
        public const string BarPourLowA = "bar_pour_low_a";
        public const string BarPourMidA = "bar_pour_mid_a";
        public const string BarPourHighA = "bar_pour_high_a";
        public const string BarPourLowB = "bar_pour_low_b";
        public const string BarPourMidB = "bar_pour_mid_b";
        public const string BarPourHighB = "bar_pour_high_b";
        public const string BarPourBloom = "bar_pour_bloom";
        public const string BarPourStart = "bar_pour_start";
        public const string BarPourStop = "bar_pour_stop";
        /// <summary>咖啡滴進下壺：細流（10／50／85% 滿三個循環）、最後的水滴（6 個變化，照滿的程度挑）。</summary>
        public const string BarServerStream1 = "bar_server_stream_1";
        public const string BarServerStream2 = "bar_server_stream_2";
        public const string BarServerStream3 = "bar_server_stream_3";
        public const string BarServerDrop = "bar_server_drop";
        /// <summary>Strada（撥桿）：閥、幫浦（a 齒輪泵：音高跟著壓力；b 葉片泵：固定的嗡＋起動、停）、低壓的水（預浸）、撥回的洩壓；咖啡流進杯子（循環）、滴完。</summary>
        public const string BarStradaValve = "bar_strada_valve";
        public const string BarStradaPumpA = "bar_strada_pump_a";
        public const string BarStradaPumpB = "bar_strada_pump_b";
        public const string BarStradaPumpStartB = "bar_strada_pumpstart_b";
        public const string BarStradaPumpStopB = "bar_strada_pumpstop_b";
        public const string BarStradaLine = "bar_strada_line";
        public const string BarStradaRelease = "bar_strada_release";
        public const string BarEspressoStream = "bar_espresso_stream";
        public const string BarEspressoDrips = "bar_espresso_drips";
        /// <summary>Leva（拉霸）：拉下來（a 機械聲為主、b 水聲為主）、彈簧帶回去（循環，很小聲）、回到頂。</summary>
        public const string BarLevaPullA = "bar_leva_pull_a";
        public const string BarLevaPullB = "bar_leva_pull_b";
        public const string BarLevaRise = "bar_leva_rise";
        public const string BarLevaTop = "bar_leva_top";
        /// <summary>手上的小動作（單次）：把手鎖上、卸下、填壓、輕敲、敲渣（3）、杯子放到滴水盤（2）、檯面（2）、溫杯區（2）、豆子倒進豆倉、粉倒進濾杯、折濾紙、放濾紙、丟濾紙、擦粉碗、EK43 的開關、拍粉桿（2）、出杯的鈴。</summary>
        public const string BarPfLock = "bar_pf_lock";
        public const string BarPfUnlock = "bar_pf_unlock";
        public const string BarTampPress = "bar_tamp_press";
        public const string BarTampTap = "bar_tamp_tap";
        public const string BarKnock = "bar_knock";
        public const string BarCupTray = "bar_cup_tray";
        public const string BarCupCounter = "bar_cup_counter";
        public const string BarCupWarmer = "bar_cup_warmer";
        public const string BarBeansHopper = "bar_beans_hopper";
        public const string BarGroundsPour = "bar_grounds_pour";
        public const string BarFilterFold = "bar_filter_fold";
        public const string BarFilterPlace = "bar_filter_place";
        public const string BarFilterToss = "bar_filter_toss";
        public const string BarTowelWipe = "bar_towel_wipe";
        public const string BarEk43Switch = "bar_ek43_switch";
        public const string BarEk43Knock = "bar_ek43_knock";
        public const string BarReadyBell = "bar_ready_bell";
        /// <summary>
        /// 打奶泡和其他：放蒸氣（單次）、進氣的嘶嘶、捲入的轟、噴濺、太深（循環）、關蒸氣、撥片；濕毛巾擦蒸氣管、搖奶缸、熱水、牛奶從瓶子倒進奶缸、攪拌（循環）、
        /// 新點單的輕鈴、甜點櫃的拉門、卡布杯連杯碟（2）、牛奶倒進杯子（循環）、奶缸敲檯面（2）、冰塊、冰箱的門、蛋糕盤（2）。
        /// </summary>
        public const string BarSteamPurge = "bar_steam_purge";
        public const string BarSteamStretch = "bar_steam_stretch";
        public const string BarSteamRoll = "bar_steam_roll";
        public const string BarSteamSpit = "bar_steam_spit";
        public const string BarSteamDeep = "bar_steam_deep";
        public const string BarSteamOff = "bar_steam_off";
        public const string BarSteamLever = "bar_steam_lever";
        public const string BarTowelWand = "bar_towel_wand";
        public const string BarPitcherSwirl = "bar_pitcher_swirl";
        public const string BarHotWater = "bar_hot_water";
        public const string BarMilkBottle = "bar_milk_bottle";
        public const string BarSpoonStir = "bar_spoon_stir";
        public const string BarOrderBell = "bar_order_bell";
        public const string BarCaseOpen = "bar_case_open";
        public const string BarCaseClose = "bar_case_close";
        public const string BarCappaSaucer = "bar_cappa_saucer";
        public const string BarMilkPour = "bar_milk_pour";
        public const string BarPitcherTap = "bar_pitcher_tap";
        public const string BarIceGlass = "bar_ice_glass";
        public const string BarFridgeOpen = "bar_fridge_open";
        public const string BarFridgeClose = "bar_fridge_close";
        public const string BarPlateCounter = "bar_plate_counter";

        // ---- 第八批（2026-12-10）：吧台音效包（使用者親自試聽過；MOSS-SoundEffect v2.0 在本機生成、後製）----
        // 不是合成的：檔案在 Audio/BarPack/Cuts/（從交接包剪出來的循環和片段，來源紀錄在 Audio/BarPack/README.md），聲音表的條目由 Editor 的 BarPackSounds 登記。
        // 所以不在 All 裡（All 的每一個都有合成函式）。發行地區有限制（Assets/ThirdParty/BarSfx/README.md）：BarAudioSpec.UseGeneratedPack 關掉就一個都不播。

        /// <summary>EK43：空轉的循環（空轉分軌）、研磨的循環（純研磨中段，疊在空轉上面）。</summary>
        public const string BarPackEk43Idle = "barpack_ek43_idle";
        public const string BarPackEk43Grind = "barpack_ek43_grind";
        /// <summary>E80S：起聲（定量檔的開頭）、研磨的循環、停（定量檔的結尾）。</summary>
        public const string BarPackE80sStart = "barpack_e80s_start";
        public const string BarPackE80sGrind = "barpack_e80s_grind";
        public const string BarPackE80sStop = "barpack_e80s_stop";
        /// <summary>Strada：出液中（幫浦、機械聲、落杯的細流混在一起）的循環、撥回的收尾。</summary>
        public const string BarPackStradaFlow = "barpack_strada_flow";
        public const string BarPackStradaRelease = "barpack_strada_release";
        /// <summary>Leva：下壓的接觸聲、保持時的機身低鳴（循環）、手帶回位的接觸聲、回到頂的輕點。</summary>
        public const string BarPackLevaPress = "barpack_leva_press";
        public const string BarPackLevaBody = "barpack_leva_body";
        public const string BarPackLevaReturn = "barpack_leva_return";
        public const string BarPackLevaTap = "barpack_leva_tap";
        /// <summary>打奶泡（近拍版）：進氣的循環、旋奶的循環、關汽的尾聲。</summary>
        public const string BarPackSteamStretch = "barpack_steam_stretch";
        public const string BarPackSteamRoll = "barpack_steam_roll";
        public const string BarPackSteamOff = "barpack_steam_off";
        /// <summary>打奶泡（Linea Micra 版）：同上。</summary>
        public const string BarPackSteam2Stretch = "barpack_steam2_stretch";
        public const string BarPackSteam2Roll = "barpack_steam2_roll";
        public const string BarPackSteam2Off = "barpack_steam2_off";

        /// <summary>吧台音效包的全部 id（不在 <see cref="All"/> 裡）。</summary>
        public static readonly string[] BarPack =
        {
            BarPackEk43Idle, BarPackEk43Grind, BarPackE80sStart, BarPackE80sGrind, BarPackE80sStop, BarPackStradaFlow, BarPackStradaRelease,
            BarPackLevaPress, BarPackLevaBody, BarPackLevaReturn, BarPackLevaTap,
            BarPackSteamStretch, BarPackSteamRoll, BarPackSteamOff, BarPackSteam2Stretch, BarPackSteam2Roll, BarPackSteam2Off,
        };

        /// <summary>這個 id 是不是吧台音效包的（發行地區的限制：總開關關掉時一個都不能播）。</summary>
        public static bool IsBarPack(string id) => id != null && id.StartsWith("barpack_", System.StringComparison.Ordinal);

        /// <summary>對話前進（2D）。</summary>
        public const string UiAdvance = "ui_advance";
        /// <summary>選項確認（2D）。</summary>
        public const string UiChoice = "ui_choice";
        /// <summary>手機收到訊息（2D）。</summary>
        public const string PhoneMessage = "phone_message";

        /// <summary>十種地面的腳步（<see cref="GroundSurfaces"/> 的順序）。</summary>
        public static readonly string[] Steps = { StepHard, StepTrain, StepWood, StepCarpet, StepAsphalt, StepGravel, StepElevator, StepBoardwalk, StepSand, StepLeaves };

        /// <summary>第四輪：五個新去處的聲音（環境聲的循環和偶爾響一下的）。</summary>
        public static readonly string[] Outings =
        {
            AmbBeachBed, AmbBeachWavesW, AmbBeachWavesC, AmbBeachWavesE, AmbBeachPinesW, AmbBeachPinesE, SfxBeachGull,
            AmbAmuseCrowd, AmbAmuseBed, AmbAmuseMusicBox, AmbAmuseGriddle, AmbAmuseWheel, AmbAmuseGondola, SfxAmuseCork,
            AmbArcadeBed, AmbArcadeCranesW, AmbArcadeCranesE, AmbArcadeRhythmA, AmbArcadeRhythmB, AmbArcadePhoto, AmbArcadeBooth, SfxArcadeCoin,
            AmbDeptBed, AmbDeptMusic, AmbDeptEscalator, AmbDeptFridge,
            AmbHillForest, AmbHillLookout, SfxHillBird,
        };

        /// <summary>第八批：咖啡吧台的聲音（全部，含兩個版本；用哪一個版本在 BarAudioSpec）。</summary>
        public static readonly string[] Bar =
        {
            BarEk43StartA, BarEk43IdleA, BarEk43GrindA, BarEk43LastA, BarEk43StopA, BarEk43StartB, BarEk43IdleB, BarEk43GrindB, BarEk43LastB, BarEk43StopB,
            BarE80sDoseA, BarE80sStartA, BarE80sGrindA, BarE80sStopA, BarE80sDoseB, BarE80sStartB, BarE80sGrindB, BarE80sStopB,
            BarPourLowA, BarPourMidA, BarPourHighA, BarPourLowB, BarPourMidB, BarPourHighB, BarPourBloom, BarPourStart, BarPourStop,
            BarServerStream1, BarServerStream2, BarServerStream3, BarServerDrop,
            BarStradaValve, BarStradaPumpA, BarStradaPumpB, BarStradaPumpStartB, BarStradaPumpStopB, BarStradaLine, BarStradaRelease, BarEspressoStream, BarEspressoDrips,
            BarLevaPullA, BarLevaPullB, BarLevaRise, BarLevaTop,
            BarPfLock, BarPfUnlock, BarTampPress, BarTampTap, BarKnock, BarCupTray, BarCupCounter, BarCupWarmer, BarBeansHopper, BarGroundsPour,
            BarFilterFold, BarFilterPlace, BarFilterToss, BarTowelWipe, BarEk43Switch, BarEk43Knock, BarReadyBell,
            BarSteamPurge, BarSteamStretch, BarSteamRoll, BarSteamSpit, BarSteamDeep, BarSteamOff, BarSteamLever, BarTowelWand, BarPitcherSwirl, BarHotWater,
            BarMilkBottle, BarSpoonStir, BarOrderBell, BarCaseOpen, BarCaseClose, BarCappaSaucer, BarMilkPour, BarPitcherTap, BarIceGlass,
            BarFridgeOpen, BarFridgeClose, BarPlateCounter,
        };

        /// <summary>全部的 id（聲音表的檢查、測試用：每一個都要在聲音表裡、都要有檔——不進版本控制的長循環可以還沒產生）。最後面是吧台的（<see cref="Bar"/>）。</summary>
        public static readonly string[] All = Join(new[]
        {
            AmbTrainRun, AmbTrainIdle, AmbPlatform, TrainRoll, TrainBrake, TrainDepart,
            DoorChime, DoorOpen, DoorClose, CarArrival,
            StepHard, StepTrain, StepWood, StepCarpet, StepAsphalt, StepGravel, StepElevator, StepBoardwalk, StepSand, StepLeaves, SeatSit, SeatStand,
            AmbCafeChatter, AmbCafeCrowd, AmbCafeRoom, AmbRestaurantChatter, AmbRestaurantCrowd, AmbRestaurantRoom, AmbAquarium,
            AmbCinemaCalmL, AmbCinemaCalmR, AmbCinemaBrightL, AmbCinemaBrightR, AmbCinemaTenseL, AmbCinemaTenseR,
            AmbBeachBed, AmbBeachWavesW, AmbBeachWavesC, AmbBeachWavesE, AmbBeachPinesW, AmbBeachPinesE, SfxBeachGull,
            AmbAmuseCrowd, AmbAmuseBed, AmbAmuseMusicBox, AmbAmuseGriddle, AmbAmuseWheel, AmbAmuseGondola, SfxAmuseCork,
            AmbArcadeBed, AmbArcadeCranesW, AmbArcadeCranesE, AmbArcadeRhythmA, AmbArcadeRhythmB, AmbArcadePhoto, AmbArcadeBooth, SfxArcadeCoin,
            AmbDeptBed, AmbDeptMusic, AmbDeptEscalator, AmbDeptFridge,
            AmbHillForest, AmbHillLookout, SfxHillBird,
            UiAdvance, UiChoice, PhoneMessage,
        }, Bar);

        static string[] Join(string[] first, string[] second)
        {
            var all = new string[first.Length + second.Length];
            first.CopyTo(all, 0);
            second.CopyTo(all, first.Length);
            return all;
        }
    }
}
