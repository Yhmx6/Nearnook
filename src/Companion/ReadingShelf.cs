using System.Linq;

namespace WhaleChat
{
    // Versioned book IDs keep bookmarks attached to the edition that was read.
    internal sealed class ReadingBook
    {
        internal readonly string Id, Title, Blurb;
        internal readonly string Author, Edition, Theme, Setting;
        internal readonly ReadingPart[] Parts;
        internal DownloadedText Download;
        internal string Region, Genre, OriginalTitle, Scope, Publisher;
        internal string Label { get { return "《"+Title+"》"+(Scope??""); } }
        internal bool Matches(string text) { return text.Contains(Title) || OriginalTitle!=null && text.IndexOf(OriginalTitle,System.StringComparison.OrdinalIgnoreCase)>=0; }
        internal bool NamesAuthor(string text)
        {
            if(Author==null)return false;
            return System.Text.RegularExpressions.Regex.Split(Author,@"（[^）]+）|、").Any(name=>name.Length>0 && (text.Contains(name) || name.Contains("·") && text.Contains(name.Split('·').Last())));
        }
        internal string Credit { get { return Author==null?"":(Region??"中国")+" · "+(Genre??"中国古典文学")+" · "+Author+
            (OriginalTitle==null?"":" · "+OriginalTitle)+" · "+(Publisher??"维基文库")+"　"+Edition; } }
        ReadingBook(string id,string title,string blurb,params ReadingPart[] parts)
        { Id=id;Title=title;Blurb=blurb;Parts=parts; }

        internal ReadingBook(string id,string title,string author,string edition,string theme,string setting,string blurb,params ReadingPart[] parts)
            :this(id,title,blurb,parts){Author=author;Edition=edition;Theme=theme;Setting=setting;}

        static readonly ReadingBook[] Originals={
            new ReadingBook("key-v1","窗台上的旧钥匙","一个旧物谜题。搬家、留白和推理小说里的线索。",
                new ReadingPart("窗台","货车拐过街角以后，小满回楼上关窗。屋里只剩下挂历，撕到了三月，纸边还卷着。窗台上躺着一把旧钥匙，底下垫着半张车票。外公搬家连空酱油瓶都舍不得丢，这回却没带走它。","钥匙的齿朝着屋里。","他把钥匙摆得这么齐，我第一反应是他还想回来。可也许这是留给谁的？","屋子都空了，他还在钥匙下面垫了张纸。我舍不得把这个很小的动作匆匆读过去。",true),
                new ReadingPart("配锁摊","菜场门口的配锁师傅把钥匙放在掌心掂了掂。他说这是黄铜的，齿上那块白斑是焊锡。小满问配过几把，他说记不清了，转身给快散架的木凳拧上一颗螺丝。","只有一把坏过的，才值得人这样补。","上一节我只想到门。现在我想知道，当初为什么宁可修它，也不配一把新的。","配锁师傅一边说话一边修凳子。读到这里，我倒有点喜欢他的手闲不下来。",false),
                new ReadingPart("车票背面","车票背面有个铅笔写的七。小满去了七号楼，敲开两家门，都没人认识外公。等她走回来，修鞋阿姨正把钉子按粗细倒进七只玻璃瓶。阿姨把她手里的车票转了半圈。","那个七，其实是个没写完的乙。","我也把那个字看成了七。认错一次，才觉得小满白跑的那趟路真有意思。","修鞋阿姨只把票转了半圈。喜欢这一下，没人笑小满走错楼。",false),
                new ReadingPart("乙字柜","旧渡口售票室后有一排铁柜，从甲排到丁。乙字柜的门上贴着退潮时刻表。小满把钥匙插到底，轻轻转了一下，门轴上的灰落到她鞋面。柜子里是十一把伞，一把比一把旧。","门开了，里面却没有一件行李。","我一路等着看他留下了什么私人物件。看到一柜子伞，我对那扇门的猜测得重来。","我原以为那是他自己的柜子。十一把大小不同的伞放在一块，忽然像好多人都来过。",true),
                new ReadingPart("借伞人","一把红伞的伞骨上缠着绷带，另有三把在伞柄上刻了姓。小满去问渡口的摆摊人。卖茶蛋的大姐想了半天，说以前下雨总有伞可借，谁顺路就把晾干的送回来。","没有登记本，只有一根挂湿伞的绳。","没人记名字，这柜伞居然没散。我这回想记住的是那根绳子。","我好喜欢晾干了再送回来这件事。比说一声谢谢多花一点点功夫。",false),
                new ReadingPart("雨点","她打给外公，电话那头正在剥毛豆。他没问哪把伞还在，只问柜门往上托一托是不是还关得住。小满推上柜门，听见顶棚响了一下，又一下。卖茶蛋的人已经在收摊。","她把刚锁好的门又打开了。","外公问的是柜门能不能用。我开始偏向另一个解释：他想让后来的人还开得了它。","她明明可以撑伞回家，却先折回来开门。我读到这儿才懂她为什么一直把钥匙攥着。",false),
                new ReadingPart("新挂钩","第二年开春，渡口候车棚多了一块木牌：伞在乙柜，钥匙在窗台。小满来换挂钩，见一个孩子把还滴水的伞挂到绳上，又伸手扶了扶木牌。她没上去教，只把挂钩拧紧。","这一次，钥匙的齿朝着门外。","读完再看第一节，我改主意了。他自己回不回来已经不重要，重要的是有人能接着把门打开。","开头是外公把钥匙放好，结尾是孩子顺手扶牌。我最喜欢这样小得几乎没人看见的交接。",true)),
            new ReadingBook("stall-v1","清晨摊上的第七只碗","一册生活细节散文，写早餐摊上的人情和街巷日常。",
                new ReadingPart("空位","街口的汤摊有六个红凳。阿枝每日开火，先用热水烫七只碗。第七只搁在案板尽头，缺口朝墙。我坐了三回，总觉得她在等一个迟到的人。她忙着往我的汤里挑葱，没听见我问。","六张凳子，七只碗。","看到七只碗我也跟着数了一遍。那只多出来的，难道真有一个固定的主人？","她连缺口朝哪边都记得。我会为了这一只碗再来读一页。",true),
                new ReadingPart("葱花","我说今天少放葱。阿枝的勺子在半空绕了一小圈，落到隔壁碗里。隔壁大叔一下得了双份，低头捞得很高兴。外面洒水车过了，街边的灰被水推成一条细线。","一勺葱花也能拐个弯。","我以为她会把葱拨回去，绕到隔壁倒更快。读到这儿我想笑。","少给一个人一点，正好多给另一个人一点。今天最喜欢这勺葱花。",false),
                new ReadingPart("迟到的人","快收摊时一辆清运车停在街角。司机小跑下来，手上还戴着半只手套。阿枝给他下了面，用的是一只新洗的蓝边碗。那只缺口碗纹丝没动。","我等的人来了，我的猜测却落了空。","原来司机也用普通碗。这个小猜想落了空，我反而更想接着往下看。","她给来得最晚的人现下一碗面。我倒不太急着猜缺口了。",false),
                new ReadingPart("歪桌脚","清早风大，有张桌子总晃。一个女孩把作业本抽出来想垫，阿枝伸手按住，弯腰从第七只碗里摸出块软木。桌子稳了，女孩的字也慢慢写直。","碗底还躺着一颗纽扣和两根皮筋。","现在谜底像是个杂物碗，可那颗纽扣是谁落下的？我还想多等一页。","幸好她先按住了作业本。桌子稳下来的那一刻，我比找到杂物碗更开心。",true),
                new ReadingPart("认领","一个穿绿外套的人认出了纽扣，向阿枝借针。她把第七只碗往前推了推，碗底多出个纸包。针头都插在一小截肥皂里。他坐下缝好纽扣，往纸包里放了两根新针。","旧针少了一根，新针多了两根。","这本账居然越算越多。我喜欢作者到这里也没说这只碗该叫什么。","一个人带走合用的东西，也留下别人用得上的。读到这儿，那只旧碗有点像一个座位。",false),
                new ReadingPart("洗碗","雨天没几个人来。阿枝把碗里的小东西排到桌上，用丝瓜瓤轻轻擦掉碗沿的油。一个路过的人伸头进来，借走皮筋扎好漏水的伞套。他走前把桌上的小东西推远了些，怕溅湿。","她把缺口重新转向了墙。","缺口朝墙的细节又出现了。现在看，是为了谁伸手时都不会刮着。","我很喜欢他借完皮筋还替别人挡了一下雨水。这摊上的人，好像都学会了留心。",false),
                new ReadingPart("开摊","入冬后，阿枝病了两天。第三天她到摊前，发现六只碗扣在干净的布上，第七只也洗过了。碗里躺着一枚新软木塞。没有人留名字，她便像平常那样烧开头一锅水。","六张凳子都空着，摊子却已经开了。","我开头还以为要等一个特别的人。读完才觉得，能来添一样东西的人，都算这只碗的主人。","结尾没人站出来道谢。一枚新软木塞，已经把我想听的话说完了。",true))
        };
        internal static readonly ReadingBook[] Shelf=Originals.Concat(ClassicShelf.Create()).Concat(WorldShelf.Create()).ToArray();
    }
    internal sealed class ReadingPart
    {
        internal readonly string Title, Text, Quote, ClueNote, EverydayNote;
        internal readonly bool Shareable;
        internal ReadingPart(string title,string text,string quote,string clue,string everyday,bool shareable,bool completeText=false)
        { Title=title;Text=completeText?text:text+"\n"+quote;Quote=quote;ClueNote=clue;EverydayNote=everyday;Shareable=shareable; }
    }
}
