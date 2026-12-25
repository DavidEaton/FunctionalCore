using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using FunctionalCore;

// Compile each call without explicit type arguments. The target types also catch
// an accidentally nested Task or Result in either of the type-changing operations.
var result = Result<int, string>.Success(7);
var source = Task.FromResult(result);
using var cancellation = new CancellationTokenSource();
var token = cancellation.Token;

static Task<long> Widen(int value, CancellationToken _) => Task.FromResult((long)value);
static Result<long, string> Convert(int value) => Result<long, string>.Success(value);
static Task<Result<long, string>> ConvertAsync(int value, CancellationToken _) => Task.FromResult(Convert(value));

Task<Result<long, string>>[] transformed =
[
    result.MapAsync(Widen),
    source.MapAsync((value, ct) => Widen(value, ct), token),
    source.MapAsync(value => (long)value),
    result.BindAsync(ConvertAsync, token),
    source.BindAsync((value, ct) => ConvertAsync(value, ct)),
    source.BindAsync(Convert)
];

var visits = 0;
void Visit(int value) => visits += value;
Task VisitAsync(int value, CancellationToken _) { Visit(value); return Task.CompletedTask; }
static string OutOfRange(int value) => $"Out of range: {value}";

Task<Result<int, string>>[] preserved =
[
    result.EnsureAsync((value, _) => Task.FromResult(value > 0), OutOfRange),
    source.EnsureAsync((value, _) => Task.FromResult(value > 0), OutOfRange, token),
    source.EnsureAsync(value => value > 0, OutOfRange),
    result.TapAsync(VisitAsync, token),
    source.TapAsync((value, ct) => VisitAsync(value, ct)),
    source.TapAsync(Visit, token)
];

foreach (var operation in transformed)
    if (await operation != Result<long, string>.Success(7L))
        throw new InvalidOperationException("Unexpected transformed result.");
foreach (var operation in preserved)
    if (await operation != result)
        throw new InvalidOperationException("Unexpected preserved result.");
if (visits != 21)
    throw new InvalidOperationException("Expected one visit per TapAsync call.");

var methods = typeof(ResultExtensions).Assembly.GetExportedTypes()
    .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
    .Where(method => method.Name.EndsWith("Async", StringComparison.Ordinal)).ToArray();
string[] names = ["MapAsync", "BindAsync", "EnsureAsync", "TapAsync"];
if (methods.Length != 12 || names.Any(name => methods.Count(method => method.Name == name) != 3))
    throw new InvalidOperationException("Expected exactly three overloads per approved operation.");
foreach (var method in methods)
{
    var last = method.GetParameters()[^1];
    if (!method.IsDefined(typeof(ExtensionAttribute)) || last.ParameterType != typeof(CancellationToken) || !last.HasDefaultValue)
        throw new InvalidOperationException($"Unexpected extension or cancellation signature on {method}.");
}

Console.WriteLine("All 12 overloads inferred and executed. Public inventory: MapAsync 3, BindAsync 3, EnsureAsync 3, TapAsync 3.");
