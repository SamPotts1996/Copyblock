using System.Security.Cryptography;
using System.Text;

namespace Copyblock.AspNetCore;

public enum DecoyTemplate { Notice, Studio, Journal, Catalogue, Coast, Unstable }

internal static class DecoyTemplates
{
    // HTML parsers normalise CRLF before checking the inline stylesheet hash.
    private static readonly string Css = """
        *{box-sizing:border-box}body{margin:auto;padding:clamp(20px,6vw,88px);font:17px/1.55 system-ui,sans-serif;color:#242629}
        header,footer{display:flex;align-items:baseline;justify-content:space-between;gap:.6rem 1rem;flex-wrap:wrap;font:650 14px system-ui,sans-serif}
        footer{border-top:1px solid;padding-top:1rem;margin-top:2rem}
        h1{font:normal clamp(2.75rem,9vw,6rem)/1 Georgia,serif;letter-spacing:-.055em;margin:.6em 0 .3em;text-wrap:balance}
        p{max-width:51ch}svg{display:block;width:100%;height:auto}strong{font-weight:800}figure{margin:0}
        .notice{max-width:46rem}.notice header{border-bottom:1px solid #cdd1d4;padding-bottom:18px}
        .notice h1{font:650 clamp(2rem,6vw,3rem)/1.15 system-ui,sans-serif;letter-spacing:-.04em;margin-top:1.3em}
        dl{margin:2rem 0;border-bottom:1px solid #d7dbdd;font-size:1rem}dl div{display:flex;flex-wrap:wrap;justify-content:space-between;gap:.4rem 1rem;border-top:1px solid #d7dbdd;padding:1rem 0}
        dt{font-weight:600}dd{font-variant-numeric:tabular-nums;margin:0}
        .studio{background:#f5f5e9;color:#172e99;max-width:84rem}.studio header{border-bottom:3px solid;padding-bottom:1rem}
        .studio strong{font-size:2rem;letter-spacing:-.07em}.studio main{display:grid;align-items:center;gap:6%;margin-top:6%}
        .studio h1{font:850 clamp(3rem,7vw,6rem)/.92 system-ui,sans-serif;letter-spacing:-.08em;margin:0}.studio p{max-width:34ch}
        .journal{background:#f8f1df;color:#46241c;font:1.23rem/1.65 Georgia,serif;max-width:56rem}
        .journal header{border-block:3px double;padding:.75rem 0}.journal h1{font-size:clamp(2.75rem,8vw,5rem);font-style:italic}
        .journal svg{float:right;width:38%;margin:0 0 1rem 1.4rem}.journal p:first-of-type::first-letter{float:left;font-size:3.7em;line-height:.85;padding-right:.09em}
        .catalogue{background:#fcfbf7;max-width:88rem}.catalogue h1{font:600 clamp(2rem,5vw,4rem)/1.1 system-ui,sans-serif;letter-spacing:-.06em;margin:1.25em 0 .65em}
        .catalogue section{display:grid;gap:2rem 1.25rem}.catalogue figcaption{display:flex;justify-content:space-between;gap:1rem;font-weight:600;margin-top:1rem}
        .catalogue p{font-size:.94rem;color:#645e53;margin:.15em 0}
        .coast{max-width:48rem;background:#f6f2e5;color:#182e36;font:18px/1.5 Georgia,serif}
        .profile{max-width:41rem;background:#fff2f2;color:#451e32;padding:clamp(18px,4vw,54px)}
        .profile strong{font:italic bold 2rem Georgia,serif;letter-spacing:-.06em;color:#bb174c}
        .profile main{background:white;border-radius:1.5rem;overflow:hidden;box-shadow:0 12px 36px #74205219;margin:1.6rem 0}
        .profile article{padding:clamp(20px,4vw,36px)}.profile h1{font:bold clamp(1.8rem,6vw,2.6rem)/1.1 Georgia,serif;margin:0 0 .3em}
        .profile p{margin:0}.profile h2{font-size:1rem;color:#af204f;margin:1.5em 0 .3em}
        @media(min-width:740px){.studio main{grid-template-columns:39% 55%}.catalogue section{grid-template-columns:repeat(3,1fr)}}
        @media(max-width:520px){.journal svg{float:none;margin:auto;width:65%}}
        """.ReplaceLineEndings("\n");

    internal static readonly string Policy =
        "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'; style-src 'sha256-" +
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Css))) + "'";

    // Pre-render the documents once. Only the template selection varies between requests.
    internal static string Render(DecoyTemplate template) => template switch
    {
        DecoyTemplate.Notice => Notice,
        DecoyTemplate.Studio => Studio,
        DecoyTemplate.Journal => Journal,
        DecoyTemplate.Catalogue => Catalogue,
        DecoyTemplate.Coast => Coast,
        DecoyTemplate.Unstable => Unstable,
        _ => throw new ArgumentOutOfRangeException(nameof(template))
    };

    private static string Page(string theme, string title, string content) => $"""
        <!doctype html><html lang="en-GB"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <meta name="robots" content="noindex,nofollow">
        <title>{title}</title><style>{Css}</style></head>
        <body class="{theme}">{content}</body></html>
        """;

    private static readonly string Notice = Page("notice", "Opening hours | The reading room", """
        <header>The reading room <span>Visitor information</span></header>
        <main><h1>Opening hours</h1>
        <p>The reading room is open four days a week. You can use a desk without booking ahead.</p>
        <dl>
          <div><dt>Tuesday to Thursday</dt><dd>10:00 – 17:00</dd></div>
          <div><dt>Friday</dt><dd>10:00 – 13:00</dd></div>
          <div><dt>Saturday to Monday</dt><dd>Closed</dd></div>
        </dl>
        <p>To see a volume from the stacks, give the shelf number to the person at the desk. We take the last request half an hour before closing.</p></main>
        """);

    private static readonly string Studio = Page("studio", "Plot &amp; Row | Foldroom", """
        <header><strong>Foldroom</strong><span>Independent design studio</span></header>
        <main><div><h1>Plot &amp; Row</h1>
        <p>A neighbourhood seed exchange needed packets that gardeners could print, fold and fill at home.</p>
        <p>We drew a set of vegetables in cut paper and gave each crop a number. Open the flap to find planting notes from the grower.</p></div>
        <svg viewBox="0 0 600 470" role="img" aria-label="Orange radish and yellow pea seed packets on a blue tabletop">
          <rect width="600" height="470" fill="#233ca8"/>
          <g transform="translate(67 66) rotate(-9 105 156)">
            <path fill="#122479" d="M15 15H229V333H15Z"/><path fill="#ff7445" d="M0 0H214V318H0Z"/>
            <path fill="#e65e31" d="M0 0H214L193 26H21Z"/>
            <g fill="#17231b"><path d="M105 153Q21 144 42 74Q113 84 105 153M109 154Q104 82 183 74Q167 147 109 154"/>
              <text x="18" y="293" font-size="20" font-weight="700">01 / Radish</text></g>
            <path fill="#fff2d2" d="M107 132C191 132 182 209 133 227Q110 236 118 261Q98 251 96 230C23 223 26 132 107 132Z"/>
            <path stroke="#ff7445" stroke-width="5" d="M35 172H77M40 187H68M130 207H175"/>
          </g>
          <g transform="translate(321 82) rotate(9 105 156)">
            <path fill="#122479" d="M15 15H229V333H15Z"/><path fill="#ffe050" d="M0 0H214V318H0Z"/>
            <path fill="#edc92e" d="M0 0H214L193 26H21Z"/>
            <path fill="#145739" d="M46 68Q38 151 168 244C63 247 8 157 46 68M56 68C169 94 188 173 178 239Q79 153 56 68"/>
            <g fill="#a5db67"><circle cx="78" cy="124" r="21"/><circle cx="109" cy="164" r="23"/><circle cx="143" cy="201" r="20"/></g>
            <text x="18" y="293" fill="#17231b" font-size="20" font-weight="700">02 / Garden pea</text>
          </g>
        </svg></main>
        <footer>Visual identity <span>Packaging and illustration</span></footer>
        """);

    private static readonly string Journal = Page("journal", "A pear on the windowsill | Quarter Acre Notes", """
        <header>Quarter Acre Notes <span>Orchard journal / September</span></header>
        <main><article><h1>A pear on the windowsill</h1>
        <svg viewBox="0 0 260 312" role="img" aria-label="Botanical study of a yellow pear with a dark green leaf">
          <ellipse cx="133" cy="287" rx="88" ry="10" fill="#d8c8a9"/>
          <path d="M133 108Q146 67 101 21" fill="none" stroke="#5e3a28" stroke-width="9"/>
          <path fill="#455535" d="M123 53Q176 2 249 35Q177 95 123 53"/>
          <path d="M126 54L232 36M177 44L158 29M199 43L182 59" fill="none" stroke="#e0cd86" stroke-width="2"/>
          <path d="M129 86C84 85 98 139 62 175C5 230 59 289 127 286C197 292 248 231 198 174C163 133 172 88 129 86Z" fill="#d4ab46" stroke="#5e3a28" stroke-width="2"/>
          <path fill="#eac75d" d="M122 92Q104 145 86 198T126 277C68 274 23 226 70 177C101 144 90 107 122 92"/>
          <path stroke="#9e5e35" stroke-width="2" fill="none" d="M154 122Q162 158 189 191T186 251M153 142Q165 173 185 201T174 255M176 207Q193 241 163 259M148 166L160 191M137 253L152 236"/>
          <path d="M126 143h1m-9 23h1m25-13h1m-46 48h1m12 6h1m-17 11h1m22 12h1m18-40h1m20 34h1m-14-8h1m24-7h1m-74 30h1" stroke="#8b5928" stroke-width="4" stroke-linecap="round"/>
        </svg>
        <p>The first pear came away in my hand while I was tying up the lowest branch. Hard as a cricket ball, still green at the neck. I carried it indoors and put it beside the sink.</p>
        <p>For a week I turned it over each time I washed the cups. Then on Tuesday morning the kitchen smelled faintly of honey.</p>
        <p>We cut it into six uneven slices and ate them standing up. I went back for the basket.</p></article></main>
        """);

    private static readonly string Catalogue = Page("catalogue", "Tableware | Bench Kiln", """
        <header>Bench Kiln <span>Stoneware / Small batch</span></header>
        <main><h1>Everyday tableware</h1>
        <section aria-label="This season’s collection">
          <figure><svg viewBox="0 0 300 330" role="img" aria-label="Rust-coloured stoneware mug with a loop handle">
            <rect width="300" height="330" fill="#e9dfd1"/><ellipse cx="163" cy="241" rx="106" ry="14" fill="#c7b9a8"/>
            <path d="M187 137C277 104 277 230 187 204" fill="none" stroke="#9c412a" stroke-width="20"/>
            <path fill="#bd5433" d="M62 105H202V215Q202 243 132 243T62 215Z"/>
            <path fill="#9c412a" d="M167 108H202V215Q202 235 167 240Z"/>
            <ellipse cx="132" cy="105" rx="67" ry="13" fill="#662e24" stroke="#db7650" stroke-width="6"/>
          </svg><figcaption>Breakfast mug <span>£24</span></figcaption><p>Iron red · 320 ml</p></figure>
          <figure><svg viewBox="0 0 300 330" role="img" aria-label="Low footed bowl with a pale blue glaze">
            <rect width="300" height="330" fill="#deded8"/><ellipse cx="165" cy="236" rx="97" ry="11" fill="#b7b9b6"/>
            <path fill="#516976" d="M98 196H202V229Q150 244 98 229Z"/>
            <path fill="#7795a2" d="M33 143H267C248 256 52 256 33 143Z"/>
            <ellipse cx="150" cy="143" rx="115" ry="27" fill="#acc1cb" stroke="#e1e8e9" stroke-width="4"/>
            <ellipse cx="163" cy="151" rx="77" ry="14" fill="#9aafb8"/>
          </svg><figcaption>Serving bowl <span>£38</span></figcaption><p>Cloud blue · 22 cm</p></figure>
          <figure><svg viewBox="0 0 300 330" role="img" aria-label="Tall olive green carafe with a pouring lip">
            <rect width="300" height="330" fill="#ebe6d8"/><ellipse cx="166" cy="266" rx="90" ry="12" fill="#cec4ac"/>
            <path fill="#697154" d="M98 65L177 70V116C177 139 216 141 216 185V246C216 273 84 273 84 246V185C84 141 123 139 123 116V97Z"/>
            <path fill="#505a42" d="M161 71H177V116C177 139 216 141 216 185V246Q216 258 182 263V189C182 145 161 139 161 114Z"/>
            <path fill="#32392a" d="M98 65Q180 56 177 70Q156 86 98 65"/>
          </svg><figcaption>Water carafe <span>£46</span></figcaption><p>Olive · 850 ml</p></figure>
        </section></main><footer>Made by hand <span>Each glaze varies slightly</span></footer>
        """);

    private static readonly string Coast = Page("coast", "Evening Tide | Far Shoal Editions", """
        <header>Far Shoal Editions <span>Coastal prints</span></header>
        <main><h1>Evening Tide</h1>
        <svg viewBox="0 0 720 300" role="img" aria-label="A vermilion sun above the harbour wall">
          <rect width="720" height="300" fill="#e6cba3"/>
          <circle cx="440" cy="138" r="95" fill="#cb5035"/>
          <path d="M0 130 132 165 206 154 339 196H720V300H0Z" fill="#577f82"/>
          <path d="M0 177 160 208 352 212V194H600V162H610V194H720V300H0Z" fill="#182e36"/>
          <path d="M24 232H230M146 256H315M368 241H470M532 276H649" stroke="#e6cba3" stroke-width="4"/>
        </svg>
        <p>The last light falls across the breakwater just as the tide turns. Each colour is cut into a separate block and printed by hand on cotton rag paper.</p></main>
        <footer>Three-colour linocut <span>42 × 18 cm</span></footer>
        """);

    private static readonly string Unstable = Page("profile", "Unstable | Dating for single horses", """
        <header><strong>Unstable</strong><span>Dating for single horses</span></header>
        <main><svg viewBox="0 0 480 300" role="img" aria-label="Chestnut pony with a white blaze and a daisy tucked into his mane">
          <rect width="480" height="300" fill="#ffbdc1"/><circle cx="243" cy="177" r="150" fill="#ffdfc5"/>
          <path fill="#578669" d="M0 245Q118 182 283 232T480 204V300H0Z"/>
          <path fill="#592c34" d="M262 83Q352 68 377 165L353 155Q400 200 398 255L363 236L407 300H242Z"/>
          <path fill="#aa5432" d="M176 300Q231 246 210 149L205 72Q282 50 318 156L376 300Z"/>
          <path fill="#713633" d="M222 165Q273 146 270 186Q261 224 207 251Q230 203 222 165"/>
          <path fill="#bf5d36" d="M168 92Q153 72 166 29Q197 53 194 77L235 79Q238 40 271 26Q276 63 257 93C303 150 242 203 208 206L150 243Q90 259 91 202L153 116Z"/>
          <path fill="#fff2dc" d="M169 100L188 105Q152 147 134 209L102 195Z"/>
          <path fill="#592c34" d="M253 78Q180 35 133 109L169 96L153 119Q201 112 213 81Z"/>
          <ellipse cx="125" cy="220" rx="48" ry="35" fill="#e7947c" transform="rotate(-19 125 220)"/>
          <g fill="#351826"><ellipse cx="199" cy="135" rx="10" ry="14"/><ellipse cx="109" cy="214" rx="6" ry="8"/></g>
          <circle cx="196" cy="130" r="4" fill="white"/>
          <path d="M121 233Q139 240 152 217" fill="none" stroke="#592c34" stroke-width="5" stroke-linecap="round"/>
          <g transform="translate(286 93)" fill="white">
            <ellipse rx="8" ry="22"/><ellipse rx="8" ry="22" transform="rotate(60)"/><ellipse rx="8" ry="22" transform="rotate(-60)"/><circle r="8" fill="#f2a11f"/>
          </g>
          <path fill="#ba224f" d="M67 98Q19 65 44 51Q60 44 67 60Q83 39 96 55Q107 73 67 98Z"/>
        </svg>
        <article><h1>Sir Trotsalot, 9</h1><p>Welsh cob · 14 hands · Newmarket</p>
        <h2>Looking for a stable relationship</h2>
        <p>I’ve got my own field, a full head of hair and no idea what a mortgage is.</p></article></main>
        """);
}
