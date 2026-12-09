namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 背景音樂的 id 和「哪個地點放哪個播放清單」的表。曲子由 Editor 的產生器（Homebound.Editor.Audio.MusicBuilder）用程式作曲、合成，
    /// 存成 Audio/Music/Generated/&lt;id&gt;.wav（不進版本控制）；曲目表是 <see cref="MusicLibrary"/>。
    /// </summary>
    public static class Music
    {
        /// <summary>咖啡廳：爵士三重奏（F 大調、108 BPM、搖擺，約 94 秒）。</summary>
        public const string CafeJazz1 = "bgm_cafe_jazz_1";
        /// <summary>咖啡廳：LoFi（D 大調、80 BPM，約 82 秒）。</summary>
        public const string CafeLofi1 = "bgm_cafe_lofi_1";
        /// <summary>水族館：極光（D 利地安、64 BPM，120 秒無縫循環）。</summary>
        public const string AquariumAurora1 = "bgm_aquarium_aurora_1";
        /// <summary>餐廳：輕的 Bossa Nova（G 大調、116 BPM，約 91 秒）。</summary>
        public const string Restaurant1 = "bgm_restaurant_1";
        /// <summary>散步 1：夜路（Eb 大調、70 BPM，溫暖的電鋼琴＋墊音，約 95 秒）。</summary>
        public const string Stroll1 = "bgm_stroll_1";
        /// <summary>散步 2：晚風（A 大調、66 BPM，安靜的環境音樂，約 93 秒）。</summary>
        public const string Stroll2 = "bgm_stroll_2";

        public static readonly string[] All = { CafeJazz1, CafeLofi1, AquariumAurora1, Restaurant1, Stroll1, Stroll2 };

        /// <summary>
        /// 地點（LocationDefinition 的 id）→ 播放清單：咖啡廳、水族館、餐廳各自的；電影院、機廠的車廂、受困的電梯不放；
        /// 其他（月台、車廂、街道、公寓電梯、他的住處、公園…，以及不認得的新地點）放「散步」。標題畫面也是「散步」（<see cref="MusicDirector"/> 指定）。
        /// </summary>
        public static MusicPlaylist PlaylistFor(string locationId)
        {
            switch (locationId)
            {
                case "cafe": return MusicPlaylist.Cafe;
                case "aquarium": return MusicPlaylist.Aquarium;
                case "restaurant": return MusicPlaylist.Restaurant;
                case "cinema":
                case "depot_car":
                case "apartment_elevator_stuck":
                    return MusicPlaylist.None;
                default: return MusicPlaylist.Stroll;
            }
        }
    }
}
