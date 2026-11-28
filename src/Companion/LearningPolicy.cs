using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace WhaleChat
{
    [DataContract]
    public sealed class LearningPolicy
    {
        static readonly string[] dimensions={"initiative","directness","exploration","draft-sharing"};
        public static string[] Dimensions {get{return (string[])dimensions.Clone();}}
        [DataMember] public bool Enabled;
        [DataMember] public string[] LockedDimensions=Dimensions.ToArray();
        [DataMember] public double SingleStep=.02, WeeklyLimit=.05, BaselineLimit=.15;
        [DataMember] public int MinDays=3, MinEvidence=3, MinContexts=2;
        internal void Validate() {
            // Enabling learning and unlocking individual dimensions are independent user settings.
            if(LockedDimensions==null || LockedDimensions.Distinct().Count()!=LockedDimensions.Length || LockedDimensions.Any(d=>!Dimensions.Contains(d)))throw new InvalidDataException("成长字段锁无效。");
            if(double.IsNaN(SingleStep) || double.IsNaN(WeeklyLimit) || double.IsNaN(BaselineLimit) || SingleStep<=0 || SingleStep>.02 || WeeklyLimit<=0 || WeeklyLimit>.05 || BaselineLimit<=0 || BaselineLimit>.15 || MinDays<3 || MinEvidence<3 || MinContexts<2)throw new InvalidDataException("成长策略超出允许范围。");
        }
    }
    [DataContract]
    public sealed class ScopeSpan
    {
        [DataMember] public int Start, Length;
        [DataMember] public string Scope, RoleplaySessionId;
    }
    public static class MessageScope
    {
        static readonly string[] scopes={"companion","roleplay","out_of_character","unknown","legacy-unscoped"};
        public static string Effective(Message message){return string.IsNullOrEmpty(message.Scope)?"legacy-unscoped":message.Scope;}
        // Old unscoped messages remain readable but are not new growth evidence.
        public static bool EligibleForNewGrowth(Message message){return !message.ContextBlocked && (Effective(message)=="companion" || Effective(message)=="out_of_character") && (message.ScopeSpans??new ScopeSpan[0]).All(s=>s.Scope=="companion" || s.Scope=="out_of_character");}
        internal static void Validate(Message message) {
            if(!scopes.Contains(Effective(message)))throw new InvalidDataException("消息作用域无效。");
            if(Effective(message)=="roleplay" && string.IsNullOrWhiteSpace(message.RoleplaySessionId))throw new InvalidDataException("角色消息缺少会话来源。");
            int end=0;
            foreach(var part in message.ScopeSpans??new ScopeSpan[0]) {
                if(part==null || !scopes.Contains(part.Scope) || part.Start<end || part.Length<=0 || part.Start<0 || (long)part.Start+part.Length>message.Text.Length || (part.Scope=="roleplay" && string.IsNullOrWhiteSpace(part.RoleplaySessionId)))throw new InvalidDataException("消息片段作用域无效。");
                end=part.Start+part.Length;
            }
        }
    }
}
