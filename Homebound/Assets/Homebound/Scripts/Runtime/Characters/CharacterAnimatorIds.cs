namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 角色 Animator 的參數和狀態名稱。
    /// Editor 的 CharacterAnimatorBuilder 用這些名稱建 Animator，執行時的 CharacterBody 用同一組名稱操作它。
    /// </summary>
    public static class CharacterAnimatorIds
    {
        public const string SeatedParameter = "Seated";
        public const string TalkingParameter = "Talking";

        public const string StandIdle = "Stand_Idle";
        public const string StandTalk = "Stand_Talk";
        public const string SitEnter = "Sit_Enter";
        public const string SitIdle = "Sit_Idle";
        public const string SitTalk = "Sit_Talk";
        public const string SitExit = "Sit_Exit";
    }
}
