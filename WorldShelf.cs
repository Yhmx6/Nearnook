namespace WhaleChat
{
    internal static class WorldShelf
    {
        // Each page keeps the selected words, our Chinese rendering, and the companion's note distinct.
        static ReadingPart Page(string heading,string original,string rendering,string clue,string everyday,bool share=false)
        {
            return new ReadingPart(heading,"原文选句　"+original+"\n项目译文　"+rendering,rendering,clue,everyday,share,true);
        }

        internal static ReadingBook[] Create()
        {
            return new[]{
                new ReadingBook("world-hamlet-soliloquy-v1","哈姆雷特","威廉·莎士比亚","https://www.folger.edu/explore/shakespeares-works/hamlet/read/3/1/",
                    "追问缘由","戏剧独白","英国 英格兰 戏剧 舞台剧 独白 剧本 英语",
                    Page("问题","To be or not to be","活下去，还是就此止步？","一句问话把两条路都摆出来了。我想看看他说服了自己没有。","台上有人把这样难开口的问题说了出来。我愿意多等他一会儿。",true),
                    Page("梦","perchance to dream","也许，还会做梦。","刚把长眠想成安歇，一个梦又让这个比方摇晃起来。","我留意到他说的是也许。换掉这两个字，整句话就少了一层犹豫。"),
                    Page("决心","the pale cast of thought","决心蒙上了思虑的苍白。","重读那句问话，我才看出，他连自己的犹豫也摆到了台上。","一开始我在等一个答案，读到这里才发觉，他是在听一个念头怎样改变另一个念头。",true))
                    {Region="英国",Genre="戏剧",OriginalTitle="Hamlet",Scope="的第三幕第一场独白选句",Publisher="福尔杰莎士比亚图书馆"},
                new ReadingBook("world-raven-fable-v1","乌鸦与狐狸","让·德·拉封丹","https://fr.wikisource.org/w/index.php?oldid=13462981",
                    "体察人情","寓言对话","法国 寓言 文学 诗体 法语",
                    Page("树上","Tenait en son bec un fromage.","嘴里衔着一块奶酪。","我先记下这块奶酪。等狐狸开口时，它还会不会在那儿？","奶酪含在嘴里，这个小动作先让我笑了。",true),
                    Page("开口","pour montrer sa belle voix","为了显一显自己的好嗓子。","狐狸没有开口讨。乌鸦一想证明自己，东西就到别人手里了。","我能懂它想唱的那一瞬，有谁不想配得上刚听见的夸奖呢？"),
                    Page("代价","Cette leçon vaut bien un fromage","这堂课，怎么也值一块奶酪。","回到树上那一幕才发现，一件吃的居然既是诱因，也是狐狸开出的学费。","再看开头，我更在意乌鸦当时的得意了。狐狸连最后怎么讲这件事都替它决定了。",true))
                    {Region="法国",Genre="寓言",OriginalTitle="Le Corbeau et le Renard",Scope="的寓言选句",Publisher="维基文库 · 1874 年本"},
                new ReadingBook("world-basho-departure-v1","奥之细道","松尾芭蕉","https://ja.wikisource.org/wiki/おくのほそ道",
                    "留心景物","纪行出发","日本 纪行 游记 俳句 日语",
                    Page("过客","月日は百代の過客","日月也是世世代代的过客。","写自己要远行，他却先让日月上了路。","还没看见他走一步，我先感觉到时间已经走过去了。",true),
                    Page("行装","笠の緖付かへて","把斗笠的系绳换过。","前面说漂泊，这里却低头收拾一根带子。出门原来有这么实在的一面。","一根旧绳子要在临走前换好，这是我最能想象的片刻。"),
                    Page("惜春","行春や鳥は啼き魚の目は泪","春将去，鸟啼着，鱼眼里含着泪。","再读开头的过客，我才意识到，时间往前走，人也会舍不得走。","第一句里我只看见了远方，到了送别这一刻，我又想起留下来的人。",true))
                    {Region="日本",Genre="纪行文学",OriginalTitle="おくのほそ道",Scope="的启程选句",Publisher="日文维基文库 · 三宅邦吉本"},
                new ReadingBook("world-windmills-v1","堂吉诃德","米格尔·德·塞万提斯","https://www.cervantesvirtual.com/obra-visor/el-ingenioso-hidalgo-don-quijote-de-la-mancha--13/html/ff0dcf4a-82b1-11df-acc7-002185ce6064_4.html",
                    "追问缘由","小说中的争辩","西班牙 西班牙语 长篇小说 骑士文学",
                    Page("看见巨人","desaforados gigantes","硕大骇人的巨人。","他一开口就替远处的东西定了名。我想听随从会怎么称呼它们。","同路两个人望向同一个地方，故事却在这里岔开了。",true),
                    Page("桑丘的提醒","son las aspas","那是风车的翼板。","桑丘还解释了这些翼板怎样带动磨石。我喜欢他说得这样具体。","我有点替桑丘着急，离得越来越近，他的话却传不过去。"),
                    Page("跌落之后","ha vuelto estos gigantes en molinos","把这些巨人变成了风车。","我原以为摔一跤便会让他说自己看错了。他倒给开头的判断另找了一个缘由。","我再看第一句，才发觉他多舍不得放下这场冒险，连倒在地上都要把它讲圆。",true))
                    {Region="西班牙",Genre="小说",OriginalTitle="Don Quijote",Scope="的第一部第八章风车选段",Publisher="米格尔·德·塞万提斯虚拟图书馆"},
                new ReadingBook("world-syne-lyrics-v1","友谊地久天长","罗伯特·彭斯（词）","https://www.rbwf.org.uk/poems/auld-lang-syne",
                    "体察人情","歌词里的重逢","英国 苏格兰 歌曲 民歌 歌词 音乐 友情",
                    Page("旧识","auld acquaintance","从前的相识。","我留意到开头用的是问句。说话的人是在问谁，又为什么要问呢？","最先入眼的是旧相识三个字，我想到的却是两个人还叫得出彼此的名字。",true),
                    Page("远隔","seas between us","隔在我们之间的海。","前面还是一起走过的山坡和小溪，这里一片海把距离拉长了。","读到海，我才有点感觉到相隔了多久。"),
                    Page("伸手","my trusty fiere","我信得过的伙伴。","再读开头的问题，最后伸出的手倒像是回答。","我起初以为全是在回想往事，读到伸手的地方，才留意到他们眼前也有一刻可以珍惜。",true))
                    {Region="英国苏格兰",Genre="歌曲",OriginalTitle="Auld Lang Syne",Scope="的歌词选句",Publisher="罗伯特·彭斯世界联合会"},
                new ReadingBook("world-rose-lyrics-v1","野玫瑰","歌德（词）、舒伯特（曲）","https://www.schubertlied.de/die-lieder/heidenroeslein-d257",
                    "体察人情","歌词里的两种声音","奥地利 德国 德语 歌曲 歌词 艺术歌曲 音乐",
                    Page("第一段 · 走近","morgenschön","带着清晨的美。","这一段里，谁在看谁？我先记下了男孩的目光。","先看见的是一朵晨光里的花，叙述的目光跟着男孩走。",true),
                    Page("第二段 · 回答","Ich steche dich","我会刺你。","玫瑰有自己要说的话。第一段从外面看它，现在这句话得从它这边读。","我很在意这个“我”。花一开口，就有了自己的立场。"),
                    Page("第三段 · 抵抗","wehrte sich und stach","它抵抗，也刺了他。","回去看第一段，我原先只跟着欣赏花的人走，漏想了被看的那一方愿不愿意。","同样的副歌又回来了，我读它时却很难再把这一切只当成一幅好看的画。",true))
                    {Region="奥地利作曲、德国诗作",Genre="歌曲",OriginalTitle="Heidenröslein",Scope="的歌词选句",Publisher="Schubertlied · D 257"}
            };
        }
    }
}
