using System.Reflection.Metadata.Ecma335;

namespace Best_language.src.front
{
    public partial class PreProcessor
    {
        private void Requires(params TokenKind[] kinds)
        {
            foreach (var kind in kinds) if (_tokens[_idx++].Token.kind != kind) throw new ArgumentException($"Requires {kind}");
        }

        private string Requires(bool getVal, params TokenKind[] kinds)
        {
            foreach (var kind in kinds) if (_tokens[_idx++].Token.kind != kind) throw new ArgumentException($"Requires {kind}");
            if (getVal) return _tokens[_idx - 1].Token.val!;
            return null!;
        }

        private bool CheckKind(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].Token.kind != kinds[i]) return false;
            }

            return true;
        }

        private bool Consume(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].Token.kind != kinds[i]) return false;
            }
            _idx += kinds.Length;
            return true;
        }

        private bool IsMacroDefined(string name) => name is "__LINE__" or "__FILE__" || _definitions.ContainsKey(name);

        private (string path, string code) ReadInclude(string headerName, bool quoted, string? currentFile)
        {
            string path;

            if (quoted && currentFile is not null)
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(currentFile))!;
                path = Path.Combine(directory, headerName);
                if (File.Exists(path)) return (path, File.ReadAllText(path));
            }

            path = Path.Combine(AppContext.BaseDirectory, "src", "libc", "include", headerName);

            if (File.Exists(path)) return (path, File.ReadAllText(path));

            throw new FileNotFoundException($"header {headerName} was not found");
        }

        private (string headerName, bool quoted) GetIncludeName(List<TokenExpansion> body)
        {
            if (body.Count == 1 && body[0].Token.kind is TokenKind.String) return (body[0].Token.val!, true);
            
            if (body.Count > 2 && body[0].Token.kind is TokenKind.LessThan && body[^1].Token.kind is TokenKind.GreaterThan)
            {
                string name = body[1].Token.info.SourceCode[body[1].Token.info.Start..body[^2].Token.info.End];
                return (name, false);
            }

            throw new ArgumentException("Unknown #include syntax");
        }

        private void ProcessFile(List<Token> tokens, string code, string? currentPath)
        {
            if (_includeDepth >= MaxIncludeDepth) throw new ArgumentException("Include limit exceeded");

            var previous = (_tokens, _currentPath, _idx, _conditionals, _lineOffset, _logicalPath);

            _tokens = tokens.ConvertAll(token => new TokenExpansion(token));

            _currentPath = currentPath;
            _idx = 0;
            _conditionals = [];
            _includeDepth++;
            _lineOffset = 0;
            _logicalPath = null;

            PreProcessCore();
            _includeDepth--;
            (_tokens, _currentPath, _idx, _conditionals, _lineOffset, _logicalPath) = previous;
        }

        private const string CodePrelude = @"
static float __u64_to_float(unsigned long long x)
{
    if ((x >> 63) == 0) return (float)(long long)x;
    
    return (float)(long long)((x >> 1) | (x & 1ULL)) * 2.0f;
}

static double __u64_to_double(unsigned long long x)
{
    long long high = (long long)(x >> 32);
    long long low = (long long)(x & 0xffffffffULL);

    return (double)high * 4294967296.0 + (double)low;
}

static unsigned long long __float_to_u64(float x)
{
    const unsigned long long high_bit = 1ULL << 63;
    const float limit = (float)(1LL << 62) * 2.0f;

    if (x < limit) return (unsigned long long)(long long)x;
    
    return high_bit +(unsigned long long)(long long)(x - limit);
}

static unsigned long long __double_to_u64(double x)
{
    const unsigned long long high_bit = 1ULL << 63;
    const float limit = (float)(1LL << 62) * 2.0f;
    
    if (x < limit) return (unsigned long long)(long long)x;

    return high_bit +(unsigned long long)(long long)(x - limit);
}
";
    }
}
