using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static partial class PhotoReference
    {
        static readonly Regex ChoiceQuestion=new Regex(
            @"(?:你(?:自己|个人)?(?:会|想|最|更|比较|愿意|最想|会想|更想|最想要|最愿意){0,3}(?:喜欢|偏爱|偏向|中意|看好|挑|选|用|留|留下|留着|保存|收藏|收进手记|带走|多看)(?:的是|的|下|着|住|一眼)?哪(?:一)?(?:张|幅|个)|" +
            @"哪(?:一)?(?:张|幅)(?:照片)?(?:你(?:觉得)?)?(?:会|让你|更让你|最让你|比较|更|最|想|愿意){0,4}(?:耐看|顺眼|好看|喜欢|中意|有意思|值得留|有感觉|对你(?:的)?胃口|合你(?:的)?眼缘|合你(?:的)?心意|打动你|多看|留下|留着|舍不得删)|" +
            @"你(?:自己)?会把哪(?:一)?张(?:留|挂|收|当|放|选)|你(?:自己)?站哪边|你(?:最|更)?(?:想|愿意)(?:把|拿)哪(?:一)?张(?:留|挂|收|当|放)|哪(?:张|幅)(?:最|更)?戳你)");
        static readonly Regex ReportedChoice=new Regex(@"[“”「」『』""]|转述|台词|没问你|别选|不用选|不要选|不是问|(?:朋友|别人|他说|她说).{0,6}(?:说|问)|^(?:他说|她说)");
        static readonly Regex Separator=new Regex(@"(?:以及|还有|还是|跟|和|与|、)");
        static readonly Regex Alternative=new Regex(@"(?:你(?:自己)?(?:更喜欢|更中意|想留|会留|会选|选)|你(?:会)?更想看).{1,50}还是.{1,50}");
        static readonly Regex NotPhotos=new Regex(@"哪张(?:票|桌|床|卡|券|牌|纸|表|专辑|唱片)|(?:书|歌|电影|沙发|桌子|门票|机票|床单|贺卡|优惠券).{0,5}(?:和|跟|还是).{0,6}(?:书|歌|电影|沙发|桌子|门票|机票|床单|贺卡|优惠券)");
        static string Detail(string s)
        {
            s=Regex.Replace(s.Trim(),@"^(?:(?:我(?:指|说)的是|我想问的是|我想问|我说|就是|那?你(?:自己)?(?:更喜欢|更中意|想留|会留|会选|选)|前几天发的|早些时候发的|之前拍的|当时发的|另?一张(?:是)?|另外一张是|还有一张是|另一张是|之前那张|之前发的|前头发的|刚才发的|后来发的|后来那张|较早那张|最早那张|刚发的|那张|那幅|把|拿|在|从)\s*)+","");
            s=Regex.Replace(s,@"(?:放(?:在)?一起(?:看)?|摆一块(?:看)?|放一块(?:看)?|之间|相比|比一比|比比|里头|里面|里选|里面选|比呢|相比呢|比)$","");
            return Hint(s.TrimEnd('呢','吧','呀','的'));
        }
        // Read descriptions around the conjunction, on either side of the question.
        static string[] References(string text)
        {
            var parts=Regex.Split(text,@"[，,。；;：:？！?!]").Select(s=>s.Trim()).Where(s=>s.Length>0).ToList();
            for(int i=0;i<parts.Count;i++){
                string clause=ChoiceQuestion.Replace(parts[i],"|").Split('|').First();
                var pair=Separator.Split(clause);
                if(pair.Length==2 && string.IsNullOrWhiteSpace(pair[0]) && i>0 && parts[i-1].Contains("张"))
                    pair[0]=parts[i-1];
                if(pair.Length==2 && pair.All(s=>Detail(s).Length>0))
                    return pair;
                if(i+1<parts.Count && clause.Contains("张") && parts[i+1].Contains("张") &&
                    !ChoiceQuestion.IsMatch(parts[i+1]) && !Separator.IsMatch(parts[i+1]) && !Regex.IsMatch(clause,"两张|哪张"))
                    return new[]{clause,parts[i+1]};
            }
            return null;
        }
        static string VisibleFeature(OwnTaste.Choice choice,int index)
        {
            // Recover the readable phrase behind the short fragments used for taste scoring.
            string feature=choice.LikedFeatures[index],best=feature;
            string picture=choice.Descriptions[index];
            foreach(Match word in Regex.Matches(choice.CardBasis,@"[\p{L}\p{Nd}]+")){
                for(int start=0;start<word.Length;start++){
                    for(int size=Math.Min(18,word.Length-start);size>best.Length;size--){
                        string part=word.Value.Substring(start,size).Trim('的','我','和','也','与','、');
                        if(part.Length>best.Length && picture.Contains(part) && part.Contains(feature)){
                            best=part;
                            break;
                        }
                    }
                }
            }
            return best;
        }
        sealed class Side
        {
            internal List<Item> Items;
            internal bool Ask;
            internal Side(List<Item> items,bool ask){Items=items;Ask=ask;}
        }
        // An explicit first, previous or latest batch is a search boundary.
        static Side ReferencedSide(List<Item> pool,string phrase,List<Message> rows)
        {
            var batch=Regex.Match(phrase,@"最早那批(?:里)?|最早发的|最先发的|先发的|上一批(?:里)?|刚发的那批(?:里)?|刚发的|最后发的|后发的");
            if(!batch.Success)return FindSide(pool,Detail(phrase),rows);
            var shares=pool.Select(i=>i.Source.MessageId).Distinct().ToList();
            int index=batch.Value.StartsWith("上一批")?shares.Count-2:
                Regex.IsMatch(batch.Value,"最早|最先|^先发")?0:shares.Count-1;
            if(index<0)return new Side(new List<Item>(),true);
            var bounded=pool.Where(i=>i.Source.MessageId==shares[index]).ToList();
            string hint=Detail(phrase.Remove(batch.Index,batch.Length));
            return hint.Length==0?new Side(bounded,bounded.Count!=1):FindSide(bounded,hint,rows);
        }
        static Side FindSide(List<Item> pool,string detail,List<Message> rows)
        {
            var items=pool.Where(i=>Matches(i,detail,rows) || PossibleDrink(i,detail) ||
                (string.IsNullOrWhiteSpace(i.Label) && (i.Cues==null || i.Cues.Length==0))).ToList();
            if(items.Count==0)return new Side(pool,true);
            return new Side(items,items.Count!=1 || !Matches(items[0],detail,rows));
        }
        static string AskSide(Message user,Side side,Side other)
        {
            user.PhotoChange=new PhotoChange{Action="ask-pair",Keys=side.Items.Select(i=>i.Key).ToArray(),
                OtherKeys=other.Items.Select(i=>i.Key).ToArray(),ConfirmOther=other.Ask};
            return (other.Items.Count==1 && !other.Ask?"要和「"+other.Items[0].Label+"」比较的另一张，":"先确认其中一张。")+Clarify(side.Items);
        }
        static string DecidePair(List<Message> rows,Message user,PersonaCard card,Side left,Side right)
        {
            if(left.Ask)return AskSide(user,left,right);
            if(right.Ask)return AskSide(user,right,left);
            if(left.Items[0].Key==right.Items[0].Key){
                var alternatives=rows.Where(Available).SelectMany(Items).Where(i=>i.Key!=left.Items[0].Key).ToList();
                if(alternatives.Count==0)return "两处描述都指到同一张，另一张也可以发给我。";
                return AskSide(user,new Side(alternatives,true),left);
            }
            return AnswerPair(rows,user,card,new List<Item>{left.Items[0],right.Items[0]},null);
        }
        static string FinishPair(List<Message> rows,Message user,PersonaCard card,PhotoChange pending,string text,string pick,bool stale)
        {
            var options=Options(rows,pending);
            var other=Options(rows,new PhotoChange{Keys=pending.OtherKeys});
            if(other.Count!=pending.OtherKeys.Length || options.Count!=pending.Keys.Length)
                return "之前要比较的照片已经有变化。再告诉我想看哪两个画面吧。";
            string detail=Detail(text);
            if(pick==null && !options.Any(i=>Matches(i,detail,rows)) &&
                !Regex.IsMatch(text,@"^(?:我(?:指|说)的是|就是)|(?:那张|那幅)(?:照片)?$"))return null;
            if(stale)return ChangedQuestion;
            var side=pick==null?FindSide(options,detail,rows):new Side(options.Where(i=>i.Key==pick).ToList(),false);
            if(side.Ask || side.Items.Count!=1)return AskSide(user,side.Items.Count==0?new Side(options,true):side,new Side(other,pending.ConfirmOther));
            var answer=side.Items;
            var remaining=other.Where(i=>i.Key!=answer[0].Key).ToList();
            if(remaining.Count==0)return DecidePair(rows,user,card,new Side(answer,false),new Side(other,false));
            return DecidePair(rows,user,card,new Side(answer,false),new Side(remaining,pending.ConfirmOther));
        }
        internal static string CompareRecalled(List<Message> rows,Message user,PersonaCard card,string pick)
        {
            var current=Pending(rows,user.When);
            return CompareOnView(rows,user,card,pick,current==null?null:current.MessageId);
        }
        internal static string CompareOnView(List<Message> rows,Message user,PersonaCard card,string pick,string pendingId)
        {
            if(user.PhotoPreviews!=null || user.Text.Length>400)return null;
            string text=user.Text.Trim().TrimEnd('。','！','!','？','?');
            if(ReportedChoice.IsMatch(text) || NotPhotos.IsMatch(text) || OwnTaste.Parse(text)!=null)return null;
            var pending=Pending(rows,user.When);
            bool question=ChoiceQuestion.IsMatch(text) || Invite.IsMatch(text) ||
                Regex.IsMatch(text,"张|幅|照片|相册") && Alternative.IsMatch(text);
            var refs=question || pending!=null && pending.PhotoChange.Action=="ask-pair"?References(text):null;
            if(question && refs==null && !Regex.IsMatch(text,"张|幅|照片|相册|摄影|手记") &&
                (pending==null || pending.PhotoChange.Action!="ask-pair"))return null;
            if(pending!=null && pending.PhotoChange.Action=="ask-pair" && !question && refs==null)
                return FinishPair(rows,user,card,pending.PhotoChange,text,pick,pending.MessageId!=pendingId);
            if(!question && (refs==null || !Regex.IsMatch(text,@"^(?:我(?:指|说)的是|就是)|(?:那张|那幅)$")))return null;
            if(pending!=null && pending.PhotoChange.Action!="ask-pair")return "刚才还没确认是哪张，先把照片指清楚吧。";
            var pool=rows.Where(Available).SelectMany(Items).ToList();
            if(pool.Count==0)return null;
            if(refs!=null){
                var left=ReferencedSide(pool,refs[0],rows);
                var right=ReferencedSide(pool,refs[1],rows);
                if(left.Items.Count==0 || right.Items.Count==0)return "之前的分享里没有那一批。你想比的是哪两个画面？";
                return DecidePair(rows,user,card,left,right);
            }
            // Only an immediately focused sibling pair has the previous one-turn invitation.
            var last=rows.LastOrDefault(m=>Event(m,user.When) && !m.ConsoleEvent);
            var focused=last!=null && last.PhotoChange!=null && last.PhotoChange.Action=="focus"?Options(rows,last.PhotoChange).SingleOrDefault():null;
            bool anyBatch=Regex.IsMatch(text,"分开|分几次|不同批|之前|前面|以前|上回|上次|之前那些");
            if(!anyBatch && focused!=null && focused.Source.PhotoPreviews.Length==2)
                return AnswerPair(rows,user,card,Items(focused.Source),focused);
            if(!anyBatch && last!=null && Available(last) && last.PhotoPreviews.Length==2)
                return AnswerPair(rows,user,card,Items(last),null);
            if(pool.Count==2)return AnswerPair(rows,user,card,pool,null);
            if(pool.Count<2)return "我这边只有一张可以对上的照片。另一张是哪张？";
            return AskSide(user,new Side(pool,true),new Side(pool,true));
        }
    }
}
