using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace Copyblock.Captcha;

public enum PuzzleKind { Symbols, Count, Sum, Sequence, OddOneOut, Direction, Largest, Mirror }

// Keep this object on the server. Render each choice in a button labelled with ChoiceLabels[i].
public sealed class Puzzle
{
    [JsonIgnore] public int AnswerIndex { get; }
    public string Instruction { get; }
    public string TargetHtml { get; }
    public IReadOnlyList<string> ChoicesHtml { get; }
    public IReadOnlyList<string> ChoiceLabels { get; }

    // Every label and every SVG path comes from the fixed vocabulary below.
    private readonly record struct Glyph(string Label, string Path)
    {
        internal string Svg(bool target)
        {
            var attributes = target ? $"role=\"img\" aria-label=\"{Label}\"" : "aria-hidden=\"true\"";
            return $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 48" fill="currentColor" focusable="false" {attributes}>{Path}</svg>""";
        }
    }

    private Puzzle(int answer, string instruction, Glyph target, Glyph correct, Glyph first, Glyph second)
    {
        AnswerIndex = answer;
        Instruction = instruction;
        TargetHtml = target.Svg(true);
        var options = new Glyph[3];
        options[answer] = correct;
        var offset = 1 + Pick(2);
        options[(answer + offset) % 3] = first;
        options[(answer + 3 - offset) % 3] = second;
        ChoicesHtml = Array.AsReadOnly(options.Select(option => option.Svg(false)).ToArray());
        ChoiceLabels = Array.AsReadOnly(options.Select(option => option.Label).ToArray());
    }

    private static int Pick(int count) => RandomNumberGenerator.GetInt32(count);
    private static string Digits(int number) => number.ToString(CultureInfo.InvariantCulture);

    public static Puzzle Create(PuzzleKind kind, int? previousAnswer = null)
    {
        if (previousAnswer is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(previousAnswer));
        var answer = previousAnswer is int last ? (last + 1 + Pick(2)) % 3 : Pick(3);
        return kind switch
        {
            PuzzleKind.Symbols => Symbols(answer),
            PuzzleKind.Count => Count(answer),
            PuzzleKind.Sum => Sum(answer),
            PuzzleKind.Sequence => Sequence(answer),
            PuzzleKind.OddOneOut => OddOneOut(answer),
            PuzzleKind.Direction => Direction(answer),
            PuzzleKind.Largest => Largest(answer),
            PuzzleKind.Mirror => Mirror(answer),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static Glyph Symbol(int index)
    {
        var symbol = CheckPage.Symbol(index);
        return new(symbol.Label, symbol.Path);
    }

    private static Puzzle Symbols(int answer)
    {
        var index = Pick(3);
        var symbol = Symbol(index);
        return new(answer, "Choose the matching symbol.", symbol, symbol,
            Symbol((index + 1) % 3), Symbol((index + 2) % 3));
    }

    private static string Text(string value, int x, int y, int size) =>
        $"""<text x="{x}" y="{y}" text-anchor="middle" font-family="system-ui,sans-serif" font-size="{size}" font-weight="800" letter-spacing="0">{value}</text>""";

    private static Glyph Number(int n) => new(Digits(n), Text(Digits(n), 24, n < 10 ? 37 : 35, n < 10 ? 36 : 31));

    private static Puzzle Numeric(int answer, string instruction, Glyph target, int number)
    {
        // Vary the distractors so the correct answer need not be the middle value.
        var alternatives = Enumerable.Range(Math.Max(1, number - 2), 5).Where(n => n != number).ToArray();
        RandomNumberGenerator.Shuffle<int>(alternatives);
        return new(answer, instruction, target, Number(number), Number(alternatives[0]), Number(alternatives[1]));
    }

    private static Puzzle Count(int answer)
    {
        var count = 2 + Pick(6);
        var cells = Enumerable.Range(0, 9).ToArray();
        RandomNumberGenerator.Shuffle<int>(cells);
        var star = Symbol(2);
        var stars = cells.Take(count).Select(i =>
            $"""<g transform="translate({i % 3 * 16} {i / 3 * 16}) scale(.333)">{star.Path}</g>""");
        var target = new Glyph(string.Join(", ", Enumerable.Repeat(star.Label, count)), string.Concat(stars));
        return Numeric(answer, "How many stars can you see?", target, count);
    }

    private static Puzzle Sum(int answer)
    {
        var a = 1 + Pick(9);
        var b = 1 + Pick(9);
        var target = new Glyph($"{a} plus {b}", Text($"{a}+{b}", 24, 30, 20));
        return Numeric(answer, "Add the two numbers.", target, a + b);
    }

    private static Puzzle Sequence(int answer)
    {
        var first = 1 + Pick(8);
        var step = 1 + Pick(4);
        var second = first + step;
        var third = second + step;
        var target = new Glyph($"{first}, {second}, {third}, then what?",
            Text(Digits(first), 12, 18, 16) + Text(Digits(second), 36, 18, 16) +
            Text(Digits(third), 12, 42, 16) + Text("?", 36, 42, 16) +
            """<path d="M24 2v44M2 24h44" fill="none" stroke="currentColor" opacity=".45"/>""");
        return Numeric(answer, "Read across each row. Keep adding the same amount. What comes next?", target, third + step);
    }

    private static Puzzle OddOneOut(int answer)
    {
        var index = Pick(3);
        var repeated = Symbol((index + 1 + Pick(2)) % 3);
        var target = new Glyph("Find the odd one out", Text("?", 24, 39, 41));
        return new(answer, "Which symbol appears only once?", target, Symbol(index), repeated, repeated);
    }

    private static Puzzle Direction(int answer)
    {
        string[] headings = ["Up", "Right", "Down", "Left"];
        Glyph Arrow(int i) => new(headings[i],
            $"""<path transform="rotate({90 * i} 24 24)" d="M24 4 3 25h13v19h16V25h13Z"/>""");
        var heading = Pick(4);
        var target = new Glyph($"Plane pointing {headings[heading].ToLowerInvariant()}",
            $"""<path transform="rotate({90 * heading} 24 24)" d="M21 6q3-8 6 0l1 12 17 11v5l-17-5-1 9 6 5v3l-9-2-9 2v-3l6-5-1-9-17 5v-5l17-11Z"/>""");
        var others = Enumerable.Range(0, 4).Where(i => i != heading).ToArray();
        RandomNumberGenerator.Shuffle<int>(others);
        return new(answer, "Which way is the plane pointing?", target, Arrow(heading), Arrow(others[0]), Arrow(others[1]));
    }

    private static Puzzle Largest(int answer)
    {
        var shape = Symbol(Pick(3));
        Glyph Sized(int size) => new($"{shape.Label}, {size} units wide",
            $"""<g transform="translate({(48 - size) / 2} {(48 - size) / 2}) scale({(size / 48d).ToString("0.###", CultureInfo.InvariantCulture)})">{shape.Path}</g>""");
        var target = new Glyph("Magnifying glass",
            """<g fill="none" stroke="currentColor" stroke-width="5" stroke-linecap="round"><circle cx="19" cy="19" r="14"/><path d="m29 29 14 14M13 19h12m-6-6v12"/></g>""");
        return new(answer, "Choose the largest shape.", target, Sized(48), Sized(32), Sized(18));
    }

    private static Puzzle Mirror(int answer)
    {
        // Bit 0 selects left/right. Bit 1 selects top/bottom.
        Glyph Corner(int index)
        {
            var left = (index & 1) == 0;
            var top = (index & 2) == 0;
            var label = $"Corner at the {(top ? "top" : "bottom")} {(left ? "left" : "right")}";
            var transform = $"translate({(left ? 0 : 48)} {(top ? 0 : 48)}) scale({(left ? "1" : "-1")} {(top ? "1" : "-1")})";
            return new(label, $"""<path transform="{transform}" d="M4 4H36V16H16V44H4Z"/>""");
        }
        var index = Pick(4);
        return new(answer, "Flip the shape from left to right. Which shape do you get?",
            Corner(index), Corner(index ^ 1), Corner(index), Corner(index ^ (2 + Pick(2))));
    }
}
