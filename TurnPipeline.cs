using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class TurnPipeline
    {
        // Observe user evidence independently from which module supplied the reply.
        // Work on a detached row; the original message text and ID are preserved.
        internal static Message Observe(Message user,string answer,List<Message> rows,PersonaCard card,
            MemoryCandidate candidate,bool modelReply,bool vision)
        {
            if(!user.Mine || user.ConsoleEvent || !ScopePolicy.IsCompanion(user) || user.ContextBlocked ||
                MemoryCycle.Control(user.Text) || PreferenceMemory.IsEdit(user.Text) || PreferenceMemory.IsLookup(user.Text))return user;
            string evidence=MixedIntent.ObservationText(user.Text);
            if(string.IsNullOrWhiteSpace(evidence))return user;
            var observed=user.Copy();observed.Text=evidence;
            if(evidence!=user.Text)candidate=null;
            if(vision)PhotoTaste.RecordVisualChoice(observed,answer);
            if(observed.Branch==null)CharacterState.Record(observed,answer);
            CompanionWishes.RecordShared(observed,answer,rows,card);
            if(modelReply)CompanionWishes.RecordPersonal(observed,answer,rows);
            DialogueLearning.Observe(observed,answer,candidate);
            DialogueLearning.Learn(observed,rows,candidate);
            MemoryCycle.Record(observed);
            // Structured capture accepts complete assertions. A separate, safe
            // clause can carry a milestone even when another clause asks a question.
            foreach(string clause in Regex.Split(evidence,@"[，,。；;！？?!]+")){
                string text=Regex.Replace(clause.Trim(),@"^(?:另外|顺便|还有|对了|话说)[，, ]*","");
                if(text.Length==0)continue;
                observed.Text=text;
                if(observed.MemoryTier==null)MemoryCycle.Record(observed);
                if(observed.PreferenceKey==null)DialogueLearning.Learn(observed,rows,null);
            }
            observed.Text=user.Text;
            return observed;
        }
    }
}
