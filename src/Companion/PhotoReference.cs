using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    [DataContract]
    public sealed class PhotoChange
    {
        [DataMember] public string Action;
        [DataMember] public string[] Keys;
        [DataMember(EmitDefaultValue=false)] public string[] OtherKeys;
        [DataMember(EmitDefaultValue=false)] public bool ConfirmOther;
        [DataMember(EmitDefaultValue=false)] public string Hint;
        // Keep the original scope available for an explicit change of mind.
        [DataMember(EmitDefaultValue=false)] public string[] InitialKeys, Clues;
        [DataMember(EmitDefaultValue=false)] public DateTime? Day;
    }

    internal static partial class PhotoReference
    {
        internal sealed class Item
        {
            internal string Key, Label, Preview;
            internal string[] Cues;
            internal int Index;
            internal Message Source;
        }
        const string Ref = @"(?<ref>[^，,。；;？！?！\n]{0,38}(?:张|幅|照片|图片)[^，,。；;？！?！\n]{0,30}?)";
        const string Time = @"(?:不过|但是|但)?(?:我)?(?:今天|今晚|现在|这次|暂时|以后|今后|往后|刚才|目前|眼下)?(?:就|也)?";
        const string Stop = @"(?:还是)?(?:先)?(?:别再|别|不要再|不要|不用再|不用|不想|不希望你|不)(?:再|急着)?(?:聊聊|聊|评一评|点评|评论|评说|评价|评|分析|谈|说说|说)";
        const string Open = @"(?:现在|这会儿)?(?:也|又|已经)?(?:可以|能|恢复)(?:继续|重新)?(?:聊聊|聊|评一评|点评|评论|评价|评|谈|说说|说)";
        static readonly Regex Pause=new Regex("^"+Time+"(?:"+Stop+Ref+"|"+Ref+Time+Stop+")(?:了|啦|吧)?$");
        static readonly Regex Resume=new Regex("^"+Time+"(?:"+Open+Ref+"|"+Ref+"(?:我改主意了[，,])?"+Time+Open+")(?:了|啦|吧)?$");
        static readonly Regex UnsafeSpeech=new Regex(@"[“”「」『』""？?]|如果|要是|假设|比如|转述|听说|据说|他说|她说|朋友说|台词|不可以|不能|不允许|没说|不是说");
        static string CommandText(string text)
        {
            text=Regex.Replace(text,@"^(?:我改主意了|我想了想|算了我改口了)[，,]\s*","");
            return Regex.Replace(text,@"(?<=[张幅的图片])[，,]\s*(?=(?:今天|今晚|现在|暂时|以后|今后|往后|这次|我改主意了|先|可以|还是|别|不用|不聊|不说))","");
        }
        internal static bool IsPause(string clause){return !UnsafeSpeech.IsMatch(clause) && Pause.IsMatch(CommandText(clause));}
        internal static bool JoinAtPause(string text,int start,int comma,int next)
        {
            if(text[comma]!='，' && text[comma]!=',')return false;
            int end=text.IndexOfAny(new[]{'，',',','。','！','？','；',';'},next);
            string combined=text.Substring(start,(end<0?text.Length:end)-start).Trim();
            return CommandText(combined)!=combined && IsPause(combined);
        }
        static string Hint(string text)
        {
            string s=Regex.Replace(text,@"^(?:我(?:指|说)的是|就是|我是说)|[，,。！!\s]|(?:最早(?:发的)?那(?:批|组)|上一(?:批|组)(?:里)?|刚发的这组|这(?:一)?(?:批|组)(?:里|中)?|前面发过的|前面发的|先前发的|先前|前面|之前发的|前几轮|今天|今晚|现在|目前|以后|今后|往后|这次|眼下|刚才|之前|刚刚|我发的|我拍的|那个|这个|这两张|两张都|那两张|那一张|这一张|那张|这张|那幅|这幅|照片|图片|里的|里面|里头|那边|可以了)|(?:的|了|吧|啦)$","");
            if(text.Contains("张") || text.Contains("幅"))s=s.TrimEnd('图');
            return s.Trim('的','里');
        }
        static string Normal(string s)
        {
            string words=Regex.Replace(s??"", @"([红黄蓝绿紫橙黑白灰粉])色(?:的)?","$1");
            // Preserve both positive clues before filler words (里/有) are removed.
            // Describes must still find the container AND its stated contents.
            words=Regex.Replace(words,@"(?<vessel>杯子|杯|碗|盘子|盘|碟子|碟|盒子|盒|篮子|篮)(?:里|内|中)(?:有|装着|放着)","${vessel}和");
            words=Regex.Replace(words,@"狗狗|小狗|狗儿","狗");
            words=Regex.Replace(words,@"时钟|钟表","钟");
            words=Regex.Replace(words,@"火车|列车","列车");
            words=Regex.Replace(words,@"奶泡花纹|奶泡图案","拉花");
            words=Regex.Replace(words,@"显示屏|电子屏幕|电子屏","显示屏");
            words=Regex.Replace(words,@"喝咖啡|饮咖啡","咖啡");
            words=Regex.Replace(words,@"大树|粗树干|树干","树");
            words=Regex.Replace(words,@"临街|街角|街旁|(?<!铁)路[旁边]","街边");
            words=Regex.Replace(words,@"大巴车?|大客车","巴士");
            words=Regex.Replace(words,@"室外|户外","露天");
            words=Regex.Replace(words,@"碟子|杯碟|茶碟","碟");
            words=Regex.Replace(words,@"脚踏车|自行车","单车");
            words=Regex.Replace(words,@"门式(?:起重机|吊车)|龙门(?:起重机|吊车|吊)","门式吊车");
            words=Regex.Replace(words,@"婴儿手推车|宝宝推车|童车推车","婴儿车");
            words=Regex.Replace(words,@"垂直电梯|升降电梯|直梯","直梯");
            words=Regex.Replace(words,@"单板雪板|单板滑雪板","单板");
            words=Regex.Replace(words,@"色彩各异|颜色各异|五颜六色|五彩缤纷","彩色");
            // Unspecified people can be named before an action or after it.
            words=Regex.Replace(words,@"(?:有人|有些人|人们|行人|人)(?:正在|在)?(?<act>撑伞|骑车|滑雪|钓鱼|拍照)|(?<act>撑伞|骑车|滑雪|钓鱼|拍照)的(?:行人|人们|人)","${act}");
            words=words.Replace("自行车","单车").Replace("雨伞","伞").Replace("雾蒙蒙","雾").Replace("雾气","雾");
            return Regex.Replace(words,@"(?:能看见|能看到|拍到|拍了|拍着|拍的是|拍的|撑着|打着|拿着|撑|里面|有|的|里|[。！\s])","").Trim();
        }
        static bool Available(Message m)
        {
            return m.Mine && ScopePolicy.IsCompanion(m) && !m.ContextBlocked && m.PhotoAllowed!=false &&
                m.MemoryTier!="removed" && m.PhotoPreviews!=null && m.PhotoPreviews.Length>0;
        }
        internal static string Key(Message m,int index){return m.MessageId+":"+index+":"+PhotoJournal.SourceId(m,index);}
        static string[] Labels(Message m)
        {
            var labels=new string[m.PhotoPreviews.Length];
            var numbered=Regex.Matches(m.Text??"",@"(?:^|[，,；;。\s])(?:第?(?<n>[一二12])张|(?<side>左|右)(?:边|侧)(?:那张)?|(?<letter>[AB])图?)[是为：:\s]*(?<desc>[^，,。；;？！?\n]{1,60})");
            foreach(Match part in numbered){
                int i=Regex.IsMatch(part.Groups["n"].Value+part.Groups["side"].Value+part.Groups["letter"].Value,"二|2|右|B")?1:0;
                if(i<labels.Length)labels[i]=part.Groups["desc"].Value.Trim();
            }
            var choice=OwnTaste.Parse(m.Text);
            for(int i=0;i<labels.Length;i++){
                if(choice!=null && choice.Domain=="摄影" && choice.Options.Length==labels.Length)
                    labels[i]=choice.Options[i]+" "+choice.Descriptions[i];
                if(string.IsNullOrWhiteSpace(labels[i]) && m.PhotoDescriptions!=null && m.PhotoDescriptions.Length==labels.Length)
                    labels[i]=m.PhotoDescriptions[i];
            }
            return labels;
        }
        static List<Item> Items(Message source)
        {
            var labels=Labels(source);
            return source.PhotoPreviews.Select((p,i)=>new Item{Source=source,Preview=p,Index=i,Key=Key(source,i),Label=labels[i],
                Cues=source.PhotoCues!=null && source.PhotoCues.Length==labels.Length?source.PhotoCues[i]:null}).ToList();
        }
        static bool Applies(PhotoChange change,DateTime now){return !change.Day.HasValue || change.Day.Value.ToLocalTime().Date==now.ToLocalTime().Date;}
        static bool Event(Message m,DateTime now){return m.Mine && !m.ContextBlocked && ScopePolicy.IsCompanion(m) && m.When<=now;}
        internal static Message Pending(List<Message> rows,DateTime now)
        {
            var last=rows.LastOrDefault(m=>m.PhotoChange!=null && Event(m,now));
            if(last==null || !last.PhotoChange.Action.StartsWith("ask-") || !Applies(last.PhotoChange,now))return null;
            if(last.PhotoChange.Action=="ask-pair" && (Options(rows,last.PhotoChange).Count!=last.PhotoChange.Keys.Length ||
                last.PhotoChange.OtherKeys==null || Options(rows,new PhotoChange{Keys=last.PhotoChange.OtherKeys}).Count!=last.PhotoChange.OtherKeys.Length))return null;
            return last;
        }
        internal static List<Item> Options(List<Message> rows,PhotoChange change)
        {
            var ids=new HashSet<string>(change.Keys.Select(k=>k.Split(':')[0]));
            return rows.Where(m=>ids.Contains(m.MessageId) && Available(m)).SelectMany(Items).Where(i=>change.Keys.Contains(i.Key)).ToList();
        }
        internal static bool Held(List<Message> rows,Message source,int index,DateTime now)
        {
            if(index<0 || source.PhotoPreviews==null || index>=source.PhotoPreviews.Length)return false;
            string key=Key(source,index);
            var pending=Pending(rows,now);
            if(pending!=null && pending.PhotoChange.Action=="ask-pause" && pending.PhotoChange.Keys.Contains(key))return true;
            foreach(var m in rows.AsEnumerable().Reverse()){
                if(!Event(m,now))continue;
                var e=m.PhotoChange;
                if(e!=null && (e.Action=="pause" || e.Action=="resume") && e.Keys.Contains(key))
                    return e.Action=="pause" && Applies(e,now);
                if(e==null && m.PhotoHoldSource==source.MessageId && m.When.ToLocalTime().Date==now.ToLocalTime().Date)return true;
            }
            return false;
        }
        internal static void Validate(List<Message> rows,Message m)
        {
            var e=m.PhotoChange;
            if(e==null)return;
            if(!m.Mine || !ScopePolicy.IsCompanion(m) || e.Keys==null || e.Keys.Length==0 ||
                !new[]{"ask-pause","ask-resume","pause","resume","cancel","ask-focus","focus","compare","compare-held","ask-pair"}.Contains(e.Action) ||
                e.Keys.Any(k=>string.IsNullOrEmpty(k)) || e.Keys.Distinct().Count()!=e.Keys.Length ||
                Options(rows,e).Count!=e.Keys.Length ||
                (e.Action=="ask-pair" && (e.OtherKeys==null || e.OtherKeys.Length==0 ||
                    Options(rows,new PhotoChange{Keys=e.OtherKeys}).Count!=e.OtherKeys.Length)))
                throw new InvalidOperationException("照片指代已改变，请重新确认。");
        }
        // Captions and cues remain per image. A generic name can match several
        // subtypes; a specific subtype must still be supported in its own right.
        static bool PhraseIn(List<string> evidence,string phrase)
        {
            if(evidence.Any(s=>s.Contains(phrase)))return true;
            // Directional names: a latte is coffee, but "coffee" alone does not prove latte art.
            string subtype=null;
            switch(phrase){
                case "巴士": subtype="校车|公交|公共汽车|客车";break;
                case "咖啡": subtype="拿铁|卡布奇诺|意式浓缩|美式咖啡";break;
                case "杯子": subtype="杯";break;
                // A short caption may name the candle arrangement by its holder.
                // This is a reference clue, not a claim that a candle is lit.
                case "蜡烛": subtype="(?<!空)烛台|烛光";break;
                case "列车": subtype="动车|机车|高铁|旅客列车";break;
                case "狗": subtype="犬|拉布拉多|金毛";break;
                case "雪地": subtype="积雪|雪坡|雪场|雪山";break;
            }
            if(subtype!=null && evidence.Any(s=>Regex.IsMatch(s,subtype)))return true;
            // A caption can describe the carriages and railway without naming the train.
            if(phrase=="列车" && evidence.Any(s=>s.Contains("车厢")) && evidence.Any(s=>Regex.IsMatch(s,"铁路|铁轨|铁路站台")))return true;
            var paint=Regex.Match(phrase,@"^(?<color>[红黄蓝绿紫橙黑白灰粉])车身$");
            if(paint.Success){
                string color=paint.Groups["color"].Value;
                return evidence.Any(s=>Regex.IsMatch(s,color+@"[红黄蓝绿紫橙黑白灰粉底条纹]*?(?:校车|公交|客车|巴士|车身)|车身(?:呈|涂成|为)?"+color));
            }
            return false;
        }
        static bool Describes(Item item,string term)
        {
            if(term.Length==0)return false;
            var evidence=new[]{item.Label}.Concat(item.Cues??new string[0]).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(Normal).ToList();
            if(PhraseIn(evidence,term))return true;
            var parts=Regex.Split(term,@"旁边|旁|边上|后面|前面|上面|下面|底下|靠着|挨着|旁侧|上方|下方|嘴叼着|叼着|停着|立在|趴在|还有|以及|和|(?<=桌)上|(?<=车头)(?=显示屏)|(?<=露天|室内|室外)(?=.)|上(?=拉花)")
                .Select(s=>s.TrimStart('是')).Where(s=>s.Length>0).ToList();
            return parts.Count>0 && (parts.Count>1 || parts[0]!=term) && parts.All(p=>PhraseIn(evidence,p));
        }

        // A visible cup can hold several drinks. Keep such an alternative in a
        // clarification, without asserting the unobserved contents of that cup.
        static bool PossibleDrink(Item item,string hint)
        {
            if(!Regex.IsMatch(Normal(hint),@"^(?:咖啡|拿铁|茶|可可)$"))return false;
            var phrases=new[]{item.Label}.Concat(item.Cues??new string[0]);
            return phrases.Any(s=>!string.IsNullOrEmpty(s) && Regex.IsMatch(s,"热饮|饮品|饮料|杯中|杯装|咖啡杯|奶泡"));
        }
        static bool Matches(Item item,string hint,List<Message> rows)
        {
            if(Regex.IsMatch(hint,@"^(?:第?[一1]张?|左边?|左侧)$"))return item.Index==0;
            if(Regex.IsMatch(hint,@"^(?:第?[二2]张?|右边?|右侧)$"))return item.Index==1;
            string term=Normal(hint);
            return term.Length>0 && (Describes(item,term) || rows.Any(m=>m.PhotoChange!=null && m.PhotoChange.Action=="pause" &&
                !m.ContextBlocked && ScopePolicy.IsCompanion(m) && m.PhotoChange.Keys.Length==1 && m.PhotoChange.Keys[0]==item.Key && Normal(m.PhotoChange.Hint)==term));
        }
        static string Clarify(List<Item> items)
        {
            var labels=items.Select(i=>i.Label).ToList();
            if(items.Count>=2 && items.Count<=4){
                var details=items.Select(i=>DistinctDetail(i,items)).ToList();
                if(items.Count==2){
                    if(details.Any(s=>s==null))details=labels;
                    if(details.All(s=>!string.IsNullOrWhiteSpace(s)) && details[0]!=details[1])
                        return "你指的是「"+details[0]+"」还是「"+details[1]+"」？说个画面细节或点一下照片就好。";
                }
                if(items.Count>2 && details.All(s=>s!=null))
                    return "你记得的是哪个画面？"+string.Join("、",details.Select(s=>"「"+s+"」"))+"。说个细节或点一下照片就好。";
            }
            return "这几张我还分不清。你记得画面里还有什么？也可以直接点照片。";
        }
        static string DistinctDetail(Item item,List<Item> options)
        {
            var phrases=(item.Cues??new string[0]).Concat(Regex.Split(item.Label??"","[，。；、,;]"));
            return phrases.FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s) && s.Length<=32 &&
                !options.Any(other=>other.Key!=item.Key && Describes(other,Normal(s))));
        }
        static readonly Regex Correction=new Regex(@"^(?:不对|(?:我)?(?:说错了|记错了|记岔了|弄错了|搞反了))[，,]\s*(?:我(?:指|说)的是|我是说|应该是|是)?(?<new>.+)$");
        static readonly Regex ColorObject=new Regex(@"^(?<color>[红黄蓝绿紫橙黑白灰粉青])(?<obj>[\u4e00-\u9fff]{2,8})$");
        static string SpokenClue(string words)
        {
            var attribute=Regex.Match(words,@"^(?<color>[红黄蓝绿紫橙黑白灰粉青])色?的是(?<noun>[^，,。]{1,12})$");
            return attribute.Success?attribute.Groups["color"].Value+attribute.Groups["noun"].Value:words;
        }
        static bool Contradicts(Item item,string clue)
        {
            var pair=ColorObject.Match(Normal(clue));
            if(!pair.Success)return false;
            string noun=Regex.Escape(pair.Groups["obj"].Value),color=pair.Groups["color"].Value;
            var colors=new HashSet<char>();
            foreach(var raw in new[]{item.Label}.Concat(item.Cues??new string[0])){
                string words=Normal(raw);
                foreach(Match mark in Regex.Matches(words,@"(?<paint>[红黄蓝绿紫橙黑白灰粉青]+)"+noun+"|"+noun+@"(?:呈|为|涂成)(?<paint>[红黄蓝绿紫橙黑白灰粉青]+)"))
                    foreach(char c in mark.Groups["paint"].Value)colors.Add(c);
            }
            return colors.Count>0 && !colors.Contains(color[0]);
        }
        static string GuardReview(List<Message> rows,Message user,string text)
        {
            if(user.PhotoPreviews!=null || !rows.Any(m=>m.PhotoChange!=null || m.PhotoHoldSource!=null))return null;
            var review=Regex.Match(text.TrimEnd('？','?'),@"^(?:(?:你觉得|你看)?" + Ref +
                @"(?:拍得|的构图|的颜色)?(?:怎么样|如何|好看吗)|(?:再|请你|你)?(?:说说|聊聊|点评一下|评价一下|分析一下)" + Ref + @")$");
            if(!review.Success)return null;
            string hint=Hint(review.Groups["ref"].Value);
            var source=rows.LastOrDefault(Available);
            if(source==null)return null;
            var options=Items(source);
            if(hint.Length>0){
                var matching=rows.Where(Available).SelectMany(Items).Where(i=>Matches(i,hint,rows) || PossibleDrink(i,hint)).ToList();
                if(matching.Count>0)options=matching;
            }
            if(!options.Any(i=>Held(rows,i.Source,i.Index,user.When)))return null;
            return options.Count==1?"这张还暂停着，我先不点评。":"有照片还暂停着。你想聊哪张？说个画面细节就好。";
        }

        // Recalling a picture sets a conversational reference, without editing its pause.
        static readonly Regex RecallPhoto=new Regex(@"^(?:(?:小鲸鱼|(?:蓝色)?大肥鱼)[，,、 ]+)?(?:(?:你又认错了|认错了|说错了|不是这张|不对)[，,。 ]*)?(?:(?:我(?:指|说)的是|我是说|还记得|你记得|昨天(?:说的|聊的)?)|(?=[^，,。？！?]{1,36}(?:那张|那幅)(?:照片|图)?[，, ]*(?:你)?还记得吗))(?<photo>[^，,。？！?]{1,36}(?:那张|那幅)(?:照片|图)?)(?:[，, ]*(?:还记得吗|你还记得吗|记得吗|吗))?[？?]?$");
        static string Recall(List<Message> rows,Message user,string text)
        {
            var mention=RecallPhoto.Match(text);
            if(!mention.Success || user.PhotoPreviews!=null)return null;
            var items=rows.Where(Available).SelectMany(Items).ToList();
            if(items.Count==0)return "我这里没有能对上这句描述的照片。";
            string hint=Hint(mention.Groups["photo"].Value.Replace("昨天",""));
            var matches=items.Where(i=>Matches(i,hint,rows) || PossibleDrink(i,hint) ||
                (string.IsNullOrWhiteSpace(i.Label) && (i.Cues==null || i.Cues.Length==0))).ToList();
            bool clear=matches.Count==1 && Matches(matches[0],hint,rows);
            if(matches.Count==0)matches=items;
            user.PhotoChange=new PhotoChange{Action=clear?"focus":"ask-focus",Keys=matches.Select(i=>i.Key).ToArray(),Hint=hint};
            return clear?Focused(rows,matches[0],user.When):Clarify(matches);
        }
        static string Focused(List<Message> rows,Item item,DateTime now)
        {
            string label=string.IsNullOrWhiteSpace(item.Label)?"你指的这张":"「"+item.Label+"」这张";
            return "嗯，是"+label+"。"+(Held(rows,item.Source,item.Index,now)?"还暂停着，我先不点评。":"");
        }
        static readonly Regex Invite=new Regex(@"^(?:(?:小鲸鱼|(?:蓝色)?大肥鱼|那|好[呀啊]?|现在呢|那现在呢|这会儿呢|现在可以说了|我想听听|换你来选)[，,。？? ]*)*(?:这两张[，, ]*)?(?:你(?:自己)?(?:更|最)?(?:喜欢|偏爱|想选|会选|中意|想留)|你选|你会挑)哪(?:一)?(?:张|幅)(?:照片)?(?:呢|呀|啊)?[？?]?$");

        static string AnswerPair(List<Message> rows,Message user,PersonaCard card,List<Item> items,Item invited)
        {
            if(items.Any(i=>Held(rows,i.Source,i.Index,user.When) && (invited==null || invited.Key!=i.Key))){
                user.PhotoChange=new PhotoChange{Action="compare-held",Keys=items.Select(i=>i.Key).ToArray()};
                return "这里还有暂停点评的照片。你想重新聊哪张？";
            }
            user.PhotoChange=new PhotoChange{Action="compare",Keys=items.Select(i=>i.Key).ToArray()};
            if(items.Any(i=>string.IsNullOrWhiteSpace(i.Label)))return "我认得你指的两张，但存下来的画面细节还不够，我暂时拿不准。";
            var choice=new OwnTaste.Choice{Domain="摄影",Options=items.Select(i=>i.Label).ToArray(),
                Descriptions=items.Select(i=>i.Label+" "+string.Join(" ",i.Cues??new string[0])).ToArray()};
            OwnTaste.Weigh(choice,rows,card);
            if(choice.Selected<0){
                if(choice.LikedFeatures.All(s=>!string.IsNullOrEmpty(s)) && !choice.Avoided.Any(a=>a))
                    return "这两张我还拿不准。一张有"+VisibleFeature(choice,0)+"，另一张有"+VisibleFeature(choice,1)+"，都是我会多看一眼的地方。";
                return "这两张我还拿不准，暂时没有特别偏向哪一张。";
            }
            string reason=choice.Reason;
            if(!string.IsNullOrEmpty(choice.MatchedFeature))
                reason="我看照片时，总会先留意"+VisibleFeature(choice,choice.Selected)+"。";
            return "我更喜欢「"+items[choice.Selected].Label+"」那张。"+reason;
        }

        internal static string Resolve(List<Message> rows,Message user,MixedIntent boundary,string pick,string pendingId)
        {
            var pending=Pending(rows,user.When);
            return ResolveOnView(rows,user,boundary,pick,pick!=null?pendingId:pending==null?null:pending.MessageId);
        }
        const string ChangedQuestion="要确认的照片已经有变化。请看当前的候选照片，再告诉我是哪个画面。";
        internal static string ResolveOnView(List<Message> rows,Message user,MixedIntent boundary,string pick,string pendingId)
        {
            string text=user.Text.Trim().TrimEnd('。','！','!',' ');
            var pending=Pending(rows,user.When);
            bool stale=pendingId!=(pending==null?null:pending.MessageId);
            if(pick!=null && (pending==null || pending.MessageId!=pendingId))return "这次确认已经结束了。";
            if(pending!=null && (Regex.IsMatch(text,@"^(?:算了[，,]?)?(?:取消这次确认|不用暂停了|先不暂停了|取消刚才的请求)$") ||
                pending.PhotoChange.Action=="ask-pair" && Regex.IsMatch(text,@"^(?:算了[，,]?)?(?:先)?(?:不比了|不选了|不用选了)$"))){
                if(stale)return ChangedQuestion;
                var remaining=Options(rows,pending.PhotoChange);
                if(remaining.Count>0)user.PhotoChange=new PhotoChange{Action="cancel",Keys=remaining.Select(i=>i.Key).ToArray()};
                return "好，刚才那次确认就取消了。";
            }
            string clause=boundary!=null?boundary.PhotoClause:text;
            if(clause==null)return null;
            var pause=Pause.Match(CommandText(clause));var resume=Resume.Match(CommandText(clause));
            bool stop=boundary!=null && (boundary.Limits&MixedIntent.Limit.Photo)!=0;
            bool open=boundary==null && resume.Success && !UnsafeSpeech.IsMatch(text);
            if(!stop && !open && pending!=null && pending.PhotoChange.Action=="ask-pair")return null;
            string shortAnswer=Regex.Replace(text,@"[，,](?:另(?:外)?一张|其余|其他那张).{0,20}(?:照常说|照常聊|可以说|可以聊|照旧)$","");
            var correction=Correction.Match(shortAnswer);
            if(correction.Success)shortAnswer=SpokenClue(correction.Groups["new"].Value);
            var reminder=RecallPhoto.Match(text);
            if(pending!=null && reminder.Success)shortAnswer=reminder.Groups["photo"].Value;
            bool correctedReference=correction.Success && (Regex.IsMatch(text,@"那张|那幅|这张|我指的是|色?的是") ||
                Options(rows,new PhotoChange{Keys=pending==null?new string[0]:pending.PhotoChange.InitialKeys??pending.PhotoChange.Keys}).Any(i=>Matches(i,Hint(shortAnswer),rows)));
            bool confirming=!stop && !open && pending!=null && user.PhotoPreviews==null && (pick!=null ||
                (!UnsafeSpeech.IsMatch(text) && (correctedReference || Regex.IsMatch(shortAnswer,@"^(?:我指的是|我说的是|就是|我是说).{1,32}$|^(?:有|带|拍到|撑|那张).{1,20}的$|^[^，,。！？?]{0,24}(?:那张|这张|那幅|那张照片|那张图|第[一二]张)(?:吧)?$") ||
                Options(rows,pending.PhotoChange).Any(i=>Matches(i,Hint(text),rows)))));
            if(stale && (confirming || pending==null && !stop && !open && Regex.IsMatch(text,@"我指的是|我说的是|那张$|那幅$")))return ChangedQuestion;
            if(!stop && !open && !confirming)return (boundary==null && pending==null?Recall(rows,user,text):null) ?? GuardReview(rows,user,text);
            string action=confirming?pending.PhotoChange.Action.Substring(4):open?"resume":"pause";
            string reference=confirming?shortAnswer:(stop?pause:resume).Groups["ref"].Value;
            string hint=pick!=null?pending.PhotoChange.Hint:Hint(reference);
            DateTime? day=confirming?pending.PhotoChange.Day:stop && boundary.PhotoToday?(DateTime?)user.When:null;
            bool all=!confirming && Regex.IsMatch(reference,@"^(?:刚才|之前|我发的|刚发的)*(?:这两张|那两张|两张|这组|这一组)(?:照片|图片|图)?(?:一起|都|全部)?$");
            bool ordinal=Regex.IsMatch(hint,@"^(?:第?[一二12]张?|左边?|右边?|左侧|右侧)$");
            List<Item> options;
            if(confirming && correction.Success && pending.PhotoChange.InitialKeys!=null)
                options=Options(rows,new PhotoChange{Keys=pending.PhotoChange.InitialKeys});
            else if(confirming)options=Options(rows,pending.PhotoChange);
            else if(Available(user))options=Items(user);
            else{
                var sources=rows.Where(Available).Reverse().ToList();
                if(sources.Count==0)return null;
                bool previous=Regex.IsMatch(clause,"之前|以前|前面|先前|上回|上次|前几轮");
                bool oldest=Regex.IsMatch(clause,@"最早(?:发的)?那(?:批|组)");
                bool prior=Regex.IsMatch(clause,@"上一(?:批|组)");
                if(prior && sources.Count<2)return "还没有可指认的上一批照片。";
                bool bounded=oldest || prior || all || ordinal || Regex.IsMatch(clause,@"这(?:一)?(?:批|组)|刚才发的|刚发的那") || hint.Length==0 && !previous && !open;
                options=bounded?Items(oldest?sources.Last():prior?sources[1]:sources[0]):sources.SelectMany(Items).ToList();
                if(open && !bounded && hint.Length==0){
                    var held=options.Where(i=>Held(rows,i.Source,i.Index,user.When)).ToList();
                    if(held.Count>0)options=held;
                }
            }
            bool heldReference=open && Regex.IsMatch(hint,@"^(?:刚才|之前)?(?:暂时)?(?:暂停|停下|先别聊)(?:过)?$");
            if(heldReference){
                options=options.Where(i=>Held(rows,i.Source,i.Index,user.When)).ToList();
                if(options.Count==0)return "之前暂停的照片已经都可以聊了。";
                hint="";
            }
            if(options.Count==0)return "之前那组照片已经不可用了。";
            var clues=confirming && !correction.Success
                ?new List<string>(pending.PhotoChange.Clues??new[]{pending.PhotoChange.Hint})
                :new List<string>();
            if(!string.IsNullOrWhiteSpace(hint) && !ordinal && !clues.Contains(hint))clues.Add(hint);
            var matches=pick!=null?options.Where(i=>i.Key==pick).ToList():
                string.IsNullOrEmpty(hint)?options:options.Where(i=>Matches(i,hint,rows)).ToList();
            var uncertain=pick==null && !all?options.Where(i=>!matches.Contains(i) && PossibleDrink(i,hint)).ToList():new List<Item>();
            // A supplemental clue only narrows the existing question. Explicit corrections
            // start over inside the original batch; an explicit thumbnail is authoritative.
            if(confirming && !correction.Success && pick==null && !ordinal && matches.Count>1){
                foreach(string earlier in clues.Where(c=>c!=hint && !string.IsNullOrEmpty(c))){
                    var joint=matches.Where(i=>Matches(i,earlier,rows)).ToList();
                    if(joint.Count>0)matches=joint;
                }
            }
            matches.AddRange(uncertain);
            bool ask=!all && (matches.Count!=1 || uncertain.Count>0);
            if(!all && !ordinal && pick==null && hint.Length>0 && matches.Count>0){
                var unknown=options.Where(i=>!matches.Contains(i) && string.IsNullOrWhiteSpace(i.Label) &&
                    (i.Cues==null || i.Cues.Length==0)).ToList();
                if(unknown.Count>0){ask=true;matches.AddRange(unknown);}
            }
            if(pick==null && !ordinal && !all && matches.Any(i=>clues.Any(c=>Contradicts(i,c)))){
                ask=true;matches=options;
            }
            if(ask && matches.Count==0)matches=options;
            if(all)matches=options;
            if(open && pending==null && !ask && matches.All(i=>!Held(rows,i.Source,i.Index,user.When)))
                return "这张已经可以聊了。";
            user.PhotoChange=new PhotoChange{Action=ask?"ask-"+action:action,Keys=matches.Select(i=>i.Key).ToArray(),Day=day,Hint=hint,
                InitialKeys=ask?(confirming?pending.PhotoChange.InitialKeys??pending.PhotoChange.Keys:options.Select(i=>i.Key).ToArray()):null,
                Clues=ask?clues.ToArray():null};
            if(!ask && day.HasValue && matches.Count==1 && matches[0].Source.PhotoPreviews.Length==1)
                user.PhotoHoldSource=matches[0].Source.MessageId;
            if(ask)return (stop?boundary.Reply+" ":"")+Clarify(matches);
            if(stop && (Available(user) && user.PhotoPreviews.Length==1 || all))return boundary.Reply;
            string label=matches.Count==1?matches[0].Label:null;
            string name=string.IsNullOrWhiteSpace(label)?"这张":"「"+label+"」这张";
            if(action=="focus")return Focused(rows,matches[0],user.When);
            if(action=="resume")return "好，"+(all?"这组照片":name)+"可以接着聊了。";
            if(stop)return boundary.Reply+(matches[0].Source.PhotoPreviews.Length>1?" 这次暂停的是"+name+"。":"");
            return "明白，"+name+"先不点评。";
        }
    }
}
