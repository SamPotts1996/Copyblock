using System.Text.Json;
using Copyblock.AspNetCore;
using Copyblock.Engine;
using Copyblock.Captcha;

// Only offline documentation gets practice examples with answers. No live session is involved.
var examples = new Dictionary<string, List<object>>();
foreach (var kind in Enum.GetValues<PuzzleKind>())
{
    var sets = examples[kind.ToString()] = [];
    int? last = null;
    for (var i = 0; i < 4; i++)
    {
        var puzzle = Puzzle.Create(kind, last);
        sets.Add(new { puzzle.Instruction, puzzle.TargetHtml, puzzle.ChoicesHtml, puzzle.ChoiceLabels, correct = puzzle.AnswerIndex });
        last = puzzle.AnswerIndex;
    }
}
var pages = Enum.GetValues<DecoyTemplate>().ToDictionary(key => key.ToString(), DecoyTemplates.Render);
File.WriteAllText(args.Single(), JsonSerializer.Serialize(new { examples, pages }, JsonSerializerOptions.Web));
