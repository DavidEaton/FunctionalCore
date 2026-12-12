using System;
using Candidates.Native;
using FunctionalCore;
using H = Candidates.Hierarchy.Outcome<string, string>;
using N = Candidates.Native.Outcome<int, int>;
using R = FunctionalCore.Result<string, string>;
using T = Candidates.Tagged.Outcome<int, int>;

static string Read(R result) => result switch
{
    R.SuccessCase s => s.Value,
    R.FailureCase f => f.Error
};

static string ReadHierarchy(H result) => result switch
{
    H.SuccessCase s => s.Value,
    H.FailureCase f => f.Error
};

static int ReadNative(N result) => result switch
{
    Success<int> s => s.Input,
    Failure<int> f => f.Input,
    null => -1
};

static void Require(bool condition)
{
    if (!condition) throw new InvalidOperationException("Probe assertion failed.");
}

static void RejectNull(Action create)
{
    try { create(); }
    catch (ArgumentNullException) { return; }
    throw new InvalidOperationException("Expected ArgumentNullException.");
}

var success = R.Success("same");
var failure = R.Failure("same");
Require(Read(success) == "same" && Read(failure) == "same" && success != failure);
Require(success.TryGetValue(out var text) && text.Length == 4);
Require(failure.TryGetError(out var error) && error.Length == 4);
Require(success with { } == success && failure with { } == failure);
Require(Result<int, int>.Failure(0).IsFailure && Result<Unit, string>.Success(default).IsSuccess);
Require(ReferenceEquals(default(R), null) && (new R[1])[0] is null);
RejectNull(() => R.Success(null!));
RejectNull(() => R.Failure(null!));

var h = H.Success("v");
Require(ReadHierarchy(h with { }) == "v" && ReadHierarchy(H.Failure("e")) == "e");
Require((new H[1])[0] is null && h != H.Failure("v"));
RejectNull(() => H.Success(null!));
RejectNull(() => H.Failure(null!));

N ok = new Success<int>(0);
N bad = new Failure<int>(0);
Require(ReadNative(ok) == 0 && ReadNative(bad) == 0 && !ok.Equals(bad));
Require(ok.Equals((N)new Success<int>(0)) && ok.GetHashCode() == ((N)new Success<int>(0)).GetHashCode());
Require(ReadNative(default) == -1 && ReadNative((new N[1])[0]) == -1);
RejectNull(() => new Success<string>(null!));
RejectNull(() => new Failure<string>(null!));

Require(T.Success(0) is { IsSuccess: true, Payload: 0 });
Require(T.Failure(0) is { IsSuccess: false, Payload: 0 });
Require((new T[1])[0] is null && T.Success(1).Equals(T.Success(1)));
RejectNull(() => Candidates.Tagged.Outcome<string, string>.Success(null!));
RejectNull(() => Candidates.Tagged.Outcome<string, string>.Failure(null!));

Require(T.Success(1).GetHashCode() == T.Success(1).GetHashCode());
Require(!T.Success(1).Equals(T.Failure(1)));

static int NativeTwoCases(N result) => result switch
{
    Success<int> s => s.Input,
    Failure<int> f => f.Input
};

try
{
    NativeTwoCases(default);
    throw new InvalidOperationException("Expected an unmatched default union.");
}
catch (System.Runtime.CompilerServices.SwitchExpressionException) { }
Console.WriteLine("Independent consumer control passed.");
