namespace Liz.Core.License;

/// <summary>
///     A NuGet license expression. Keep its original spelling for reports and a postfix form for validation.
/// </summary>
internal sealed class LicenseExpression
{
    private readonly List<string> _postfix;

    private LicenseExpression(string text, List<string> postfix)
    {
        Text = text;
        _postfix = postfix;
        Types = postfix.Where(token => token is not ("AND" or "OR")).Distinct().ToArray();
    }

    public string Text { get; }

    public IReadOnlyList<string> Types { get; }

    // See https://learn.microsoft.com/en-us/nuget/reference/nuspec#license
    // Return null for a single identifier or an unrecognized value so it retains its existing handling.
    public static LicenseExpression? TryParse(string text)
    {
        var tokens = text.Replace("(", " ( ").Replace(")", " ) ")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2)
        {
            return null;
        }

        var output = new List<string>();
        var operators = new Stack<string>();
        var needsOperand = true;
        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (needsOperand)
            {
                if (token == "(")
                {
                    operators.Push(token);
                    continue;
                }

                if (!IsIdentifier(token.EndsWith('+') ? token[..^1] : token))
                {
                    return null;
                }

                // A license and its exception form one choice.
                if (i + 1 < tokens.Length && tokens[i + 1] == "WITH")
                {
                    if (i + 2 >= tokens.Length || !IsIdentifier(tokens[i + 2]))
                    {
                        return null;
                    }

                    token = $"{token} WITH {tokens[i + 2]}";
                    i += 2;
                }

                output.Add(token);
                needsOperand = false;
            }
            else if (token == ")")
            {
                while (operators.TryPeek(out var op) && op != "(")
                {
                    output.Add(operators.Pop());
                }

                if (!operators.TryPop(out _))
                {
                    return null;
                }
            }
            else if (token is "AND" or "OR")
            {
                // AND binds more tightly than OR. Parentheses delimit each group.
                while (operators.TryPeek(out var op) && op != "(" && (op == "AND" || token == "OR"))
                {
                    output.Add(operators.Pop());
                }

                operators.Push(token);
                needsOperand = true;
            }
            else
            {
                return null;
            }
        }

        if (needsOperand || operators.Contains("("))
        {
            return null;
        }

        output.AddRange(operators);
        return new LicenseExpression(text, output);
    }

    public bool IsSatisfiedBy(Func<string, bool> isAllowed)
    {
        var values = new Stack<bool>();
        foreach (var token in _postfix)
        {
            if (token is "AND" or "OR")
            {
                var right = values.Pop();
                var left = values.Pop();
                values.Push(token == "AND" ? left && right : left || right);
            }
            else
            {
                values.Push(isAllowed(token));
            }
        }

        return values.Pop();
    }

    private static bool IsIdentifier(string text)
    {
        return text is not ("" or "AND" or "OR" or "WITH") &&
               text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.');
    }
}
