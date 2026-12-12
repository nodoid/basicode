using BasiCode4.Core;

namespace BasiCode4.Tests;

public class InterpreterTests
{
    private const string Header = TestSupport.Header;

    private static string Program(params string[] body) =>
        string.Join("\n", new[] { Header }.Concat(body).Append("1999 GOTO 950"));

    private static string Run(string source, out Interpreter interpreter) =>
        TestSupport.Run(source, out interpreter);

    [Fact]
    public void PrintsLiteralsNumbersAndSuppressesNewlines()
    {
        var output = Run(Program(
            "1010 PRINT \"HELLO\"; 1 + 2",
            "1020 PRINT 1.5; \"!\"",
            "1030 PRINT",
            "1040 PRINT \"NO NEWLINE\";",
            "1050 PRINT \"DONE\""), out var interpreter);

        Assert.Equal("HELLO3\n1.5!\n\nNO NEWLINEDONE\n", output);
        Assert.True(interpreter.IsFinished);
        Assert.True(interpreter.Steps > 0);
    }

    [Fact]
    public void PrintTabMovesTheCursor()
    {
        var output = Run(Program("1010 PRINT \"AB\"; TAB(5); \"C\""), out _);
        Assert.Equal("AB  C\n", output);
    }

    [Fact]
    public void TabMustBePositive()
    {
        Assert.Contains("TAB", TestSupport.RunFails(Program("1010 PRINT TAB(0); \"C\"")).Message);
    }

    [Fact]
    public void StoresScalarAndStringVariables()
    {
        var output = Run(Program(
            "1010 A = 5: A$ = \"X\"",
            "1020 B$ = A$ + \"Y\"",
            "1030 PRINT A; B$"), out _);
        Assert.Equal("5XY\n", output);
    }

    [Fact]
    public void StartsVariablesAtZeroAndEmptyString()
    {
        var output = Run(Program(
            "1010 PRINT B; \"[\"; B$; \"]\""), out _);
        Assert.Equal("0[]\n", output.Replace(" ", string.Empty));
    }

    [Fact]
    public void EnforcesNumericAndStringTypes()
    {
        Assert.Contains("Type mismatch", TestSupport.RunFails(Program("1010 A = \"X\"")).Message);
        Assert.Contains("Type mismatch", TestSupport.RunFails(Program("1010 A$ = 1")).Message);
        Assert.Contains("Numeric expression", TestSupport.RunFails(Program("1010 FOR I = \"X\" TO 2")).Message);
        Assert.Contains("string", TestSupport.RunFails(Program("1010 PRINT 1 + \"X\"")).Message);
        Assert.Contains("string", TestSupport.RunFails(Program("1010 PRINT 1 AND \"X\"")).Message);
        Assert.Contains("condition", TestSupport.RunFails(Program("1010 IF \"X\" THEN 1020\n1020 GOTO 950")).Message);
        Assert.Contains("compare", TestSupport.RunFails(Program("1010 IF 1 = \"X\" THEN 1020\n1020 GOTO 950")).Message);
    }

    [Fact]
    public void EvaluatesArithmeticComparisonsAndLogic()
    {
        var output = Run(Program(
            "1010 PRINT 7 / 2; 2 ^ 3; 7 - 2; 3 * 4",
            "1020 PRINT 1 = 1; 1 <> 2; 1 < 2; 2 > 1; 2 <= 2; 2 >= 3",
            "1030 PRINT 1 AND 0; 1 OR 0; NOT 0",
            "1040 PRINT \"A\" < \"B\"; \"B\" = \"B\"",
            "1050 PRINT \"NO\" + \"PE\""), out _);
        Assert.Equal("3.58512\n111110\n011\n11\nNOPE\n", output);
    }

    [Fact]
    public void DivisionByZeroFails()
    {
        Assert.Contains("Division by zero", TestSupport.RunFails(Program("1010 PRINT 1 / 0")).Message);
    }

    [Fact]
    public void IfJumpsAndRunsConditionalStatements()
    {
        var jumped = Run(Program(
            "1010 IF 1 THEN 1030",
            "1020 PRINT \"NO\": GOTO 950",
            "1030 PRINT \"YES\": GOTO 950"), out _);
        Assert.Equal("YES\n", jumped);

        var body = Run(Program(
            "1010 IF 1 THEN PRINT \"A\": PRINT \"B\"",
            "1020 IF 0 THEN PRINT \"C\": PRINT \"D\"",
            "1030 PRINT \"E\""), out _);
        Assert.Equal("A\nB\nE\n", body);
    }

    [Fact]
    public void IfFalseSkipsTheWholeBody()
    {
        var output = Run(Program(
            "1010 IF 1 = 2 THEN PRINT \"A\": PRINT \"B\"",
            "1020 PRINT \"C\""), out _);
        Assert.Equal("C\n", output);
    }

    [Fact]
    public void NestedIfBodiesWork()
    {
        var output = Run(Program(
            "1010 IF 1 THEN IF 1 THEN PRINT \"DEEP\"",
            "1020 PRINT \"END\""), out _);
        Assert.Equal("DEEP\nEND\n", output);
    }

    [Fact]
    public void ForLoopsCountUpAndDown()
    {
        var up = Run(Program(
            "1010 FOR I = 1 TO 3",
            "1020 PRINT I;",
            "1030 NEXT I"), out _);
        Assert.Equal("123", up);

        var down = Run(Program(
            "1010 FOR I = 3 TO 1 STEP -1",
            "1020 PRINT I;",
            "1030 NEXT I"), out _);
        Assert.Equal("321", down);

        var nested = Run(Program(
            "1010 FOR I = 1 TO 2",
            "1020 FOR J = 1 TO 2",
            "1030 PRINT I; J",
            "1040 NEXT J, I"), out _);
        Assert.Equal("11\n12\n21\n22\n", nested);

        var precision = Run(Program(
            "1010 A=1: A#=2: A!=3",
            "1020 PRINT A; A#; A!"), out _);
        Assert.Equal("333\n", precision);

        var stepped = Run(Program(
            "1010 FOR I = 1 TO 5 STEP 2",
            "1020 PRINT I;",
            "1030 NEXT I"), out _);
        Assert.Equal("135", stepped);
    }

    [Fact]
    public void NestedLoopsWork()
    {
        var output = Run(Program(
            "1010 FOR I = 1 TO 2",
            "1020 FOR J = 1 TO 2",
            "1030 PRINT I; J; \",\";",
            "1040 NEXT J",
            "1050 NEXT I"), out _);
        Assert.Equal("11,12,21,22,", output);
    }

    [Fact]
    public void LoopErrorsAreReported()
    {
        Assert.Contains("NEXT without FOR", TestSupport.RunFails(Program("1010 NEXT I")).Message);
        Assert.Contains("does not match", TestSupport.RunFails(Program(
            "1010 FOR I = 1 TO 2",
            "1020 NEXT J")).Message);

    }

    [Fact]
    public void ZeroStepLoopHitsTheStepLimit()
    {
        var error = TestSupport.RunFails(
            Program(
                "1010 FOR I = 1 TO 2 STEP 0",
                "1020 NEXT I"),
            new StringTerminal(),
            new InterpreterOptions { MaxSteps = 100 });
        Assert.Contains("step limit", error.Message);
    }

    [Fact]
    public void GosubAndReturnWork()
    {
        var output = Run(Program(
            "1010 GOSUB 1050",
            "1020 PRINT \"BACK\"",
            "1030 GOTO 950",
            "1050 PRINT \"SUB\"",
            "1060 RETURN"), out _);
        Assert.Equal("SUB\nBACK\n", output);
    }

    [Fact]
    public void ReturnWithoutGosubFails()
    {
        Assert.Contains("RETURN without GOSUB", TestSupport.RunFails(Program("1010 RETURN")).Message);
    }

    [Fact]
    public void GosubDepthIsLimited()
    {
        var source = Program(
            "1010 GOSUB 1020",
            "1020 GOSUB 1020",
            "1030 RETURN");
        Assert.Contains(
            "too deep",
            TestSupport.RunFails(source, new StringTerminal(), new InterpreterOptions { MaxCallDepth = 2 }).Message);
    }

    [Fact]
    public void OnGotoAndOnGosubSelectTargets()
    {
        var gotoOutput = Run(Program(
            "1010 ON 2 GOTO 1040, 1050",
            "1020 PRINT \"NO\": GOTO 950",
            "1040 PRINT \"ONE\": GOTO 950",
            "1050 PRINT \"TWO\": GOTO 950"), out _);
        Assert.Equal("TWO\n", gotoOutput);

        var gosubOutput = Run(Program(
            "1010 ON 1 GOSUB 1050",
            "1020 PRINT \"BACK\"",
            "1030 GOTO 950",
            "1050 PRINT \"SUB\": RETURN"), out _);
        Assert.Equal("SUB\nBACK\n", gosubOutput);
    }

    [Fact]
    public void OnZeroContinuesAndOtherValuesFail()
    {
        var output = Run(Program(
            "1010 ON 0 GOTO 1030",
            "1020 PRINT \"NEXT\"",
            "1030 PRINT \"DONE\""), out _);
        Assert.Equal("NEXT\nDONE\n", output);

        Assert.Contains("outside", TestSupport.RunFails(Program("1010 ON 3 GOTO 1020\n1020 GOTO 950")).Message);
        Assert.Contains("outside", TestSupport.RunFails(Program("1010 ON -1 GOTO 1020\n1020 GOTO 950")).Message);
    }

    [Fact]
    public void ReadsDataInOrderAndRestoreResets()
    {
        var output = Run(Program(
            "1010 READ A, B$",
            "1020 PRINT A; B$",
            "1030 READ C",
            "1040 PRINT C",
            "1050 RESTORE",
            "1060 READ D",
            "1070 PRINT D",
            "1080 DATA 1, \"X\", 2"), out _);
        Assert.Equal("1X\n2\n1\n", output);
    }

    [Fact]
    public void ReadsIntoArrays()
    {
        var output = Run(Program(
            "1010 DIM A(1)",
            "1020 READ A(0), A(1)",
            "1030 PRINT A(0); A(1)",
            "1040 DATA 4, 5"), out _);
        Assert.Equal("45\n", output);
    }

    [Fact]
    public void ReadErrorsAreReported()
    {
        Assert.Contains("past the end", TestSupport.RunFails(Program(
            "1010 READ A, B",
            "1020 DATA 1")).Message);
        Assert.Contains("type mismatch", TestSupport.RunFails(Program(
            "1010 READ A$",
            "1020 DATA 1")).Message);
    }

    [Fact]
    public void DimensionsArraysAndSupportsTwoDimensions()
    {
        var output = Run(Program(
            "1010 DIM A(2), B$(1)",
            "1020 A(0) = 5: A(2) = 7: B$(1) = \"X\"",
            "1030 PRINT A(0); A(2); B$(1)",
            "1040 DIM M(1, 1)",
            "1050 M(1, 0) = 9",
            "1060 PRINT M(1, 0)"), out _);
        Assert.Equal("57X\n9\n", output);
    }

    [Fact]
    public void ArraysStartZeroedAndEmpty()
    {
        var output = Run(Program(
            "1010 DIM A(1), B$(1)",
            "1020 PRINT A(0); A(1); \"[\"; B$(0); \"]\""), out _);
        Assert.Equal("00[]\n", output);
    }

    [Fact]
    public void ArrayErrorsAreReported()
    {
        Assert.Contains("before DIM", TestSupport.RunFails(Program("1010 PRINT A(0)")).Message);
        Assert.Contains("already dimensioned", TestSupport.RunFails(Program(
            "1010 DIM A(1)",
            "1020 DIM A(2)")).Message);
        Assert.Contains("outside", TestSupport.RunFails(Program(
            "1010 DIM A(1)",
            "1020 PRINT A(2)")).Message);
        Assert.Contains("index", TestSupport.RunFails(Program(
            "1010 DIM A(1, 1)",
            "1020 PRINT A(0)")).Message);
        Assert.Contains("Type mismatch", TestSupport.RunFails(Program(
            "1010 DIM A$(1)",
            "1020 A$(0) = 1")).Message);
        Assert.Contains("whole number", TestSupport.RunFails(Program(
            "1010 DIM A(1)",
            "1020 PRINT A(1.5)")).Message);
        Assert.Contains("too large", TestSupport.RunFails(Program("1010 DIM A(32767, 32767)")).Message);
    }

    [Fact]
    public void DimSupportsExpressionsAndRejectsNegativeBounds()
    {
        var output = TestSupport.RunRaw(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 DIM A(1 + 1)\n" +
            "1020 A(2) = 3\n" +
            "1030 PRINT A(2)\n" +
            "1040 GOTO 950",
            out _);
        Assert.Equal("3\n", output);

        Assert.Contains("between", TestSupport.RunFails(
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 DIM A(-1)\n" +
            "1020 GOTO 950").Message);
    }

    [Fact]
    public void DefinesAndCallsUserFunctions()
    {
        var output = Run(Program(
            "1010 DEF FNS(X) = X * X",
            "1020 PRINT FNS(7)",
            "1030 Y = 9",
            "1040 DEF FNT(X) = X + 1",
            "1050 PRINT FNT(1); Y"), out _);
        Assert.Equal("49\n29\n", output);
    }

    [Fact]
    public void RecursiveUserFunctionsAreRejected()
    {
        var source =
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 DEF FNR(X) = FNR(X)\n" +
            "1020 PRINT FNR(1)\n" +
            "1030 GOTO 950";
        Assert.Contains("Recursive", TestSupport.RunFails(source).Message);
    }

    [Fact]
    public void UndefinedUserFunctionsFailAtRuntime()
    {
        var source =
            "1000 A=1000: GOTO 20: REM T\n" +
            "1010 PRINT FNZ(1)\n" +
            "1020 GOTO 950";
        Assert.Contains("not defined", TestSupport.RunFails(source).Message);
    }

    [Fact]
    public void InputReadsNumbersStringsAndPrompts()
    {
        var terminal = new StringTerminal(["42", "TEXT", "PROMPTED"]);
        var output = TestSupport.Run(Program(
            "1010 INPUT A",
            "1020 INPUT B$",
            "1030 INPUT \"P\"; C$",
            "1040 PRINT A; B$; C$"), terminal, out _);
        Assert.Equal("P42TEXTPROMPTED\n", output);
    }

    [Fact]
    public void InputErrorsAreReported()
    {
        Assert.Contains("not a valid number", TestSupport.RunFails(
            Program("1010 INPUT A"),
            new StringTerminal(["ABC"])).Message);
        Assert.Contains("End of input", TestSupport.RunFails(
            Program("1010 INPUT A")).Message);
        Assert.Contains("longer than 255", TestSupport.RunFails(
            Program("1010 INPUT A$"),
            new StringTerminal([new string('X', 256)])).Message);
    }

    [Fact]
    public void InputReadsAListFromOneLine()
    {
        var terminal = new StringTerminal(["6,7,OK"]);
        var output = TestSupport.Run(Program(
            "1010 INPUT A,B,S$",
            "1020 PRINT A*B; S$"), terminal, out _);
        Assert.Equal("42OK\n", output);

        Assert.Contains("expected 2 values", TestSupport.RunFails(
            Program("1010 INPUT A,B"),
            new StringTerminal(["1"])).Message);
    }

    [Fact]
    public void IfElseChoosesOneBranch()
    {
        var output = Run(Program(
            "1010 A=1",
            "1020 IF A=1 THEN PRINT \"T\" ELSE PRINT \"F\"",
            "1030 IF A=2 THEN PRINT \"T2\" ELSE PRINT \"F2\"",
            "1040 IF A=3 THEN 1060 ELSE 1050",
            "1050 PRINT \"ELSE\"",
            "1060 GOTO 950"), out _);
        Assert.Equal("T\nF2\nELSE\n", output);
    }

    [Fact]
    public void RunRestartsTheProgram()
    {
        var error = TestSupport.RunFails(
            Program(
                "1010 A = 1",
                "1020 PRINT \"AGAIN\"",
                "1030 RUN"),
            new StringTerminal(),
            new InterpreterOptions { MaxSteps = 20 });
        Assert.Contains("step limit", error.Message);
    }

    [Fact]
    public void RuntimeInitialisationSetsScreenVariablesAndKeepsA()
    {
        var output = Run(Program(
            "1010 PRINT A; HO; VE; HG; VG"), out _);
        Assert.Equal("10003923319199\n", output);
    }

    [Fact]
    public void ProgramWithoutHeaderStartsAtFirstLine()
    {
        var output = Run("1010 PRINT \"START\"\n1020 GOTO 950", out _);
        Assert.Equal("START\n", output);
    }

    [Fact]
    public void JumpErrorsAreReported()
    {
        Assert.Contains("Undefined line", TestSupport.RunFails(Program("1010 GOTO 1800")).Message);
        Assert.Contains("runtime entry", TestSupport.RunFails(Program("1010 GOTO 100")).Message);
        Assert.Contains("Undefined line", TestSupport.RunFails(Program("1010 GOSUB 1800")).Message);
        Assert.Contains("runtime routine", TestSupport.RunFails(Program("1010 GOSUB 10")).Message);
        Assert.Contains("runtime routine", TestSupport.RunFails(Program("1010 GOSUB 999")).Message);
    }

    [Fact]
    public void StepLimitStopsInfiniteJumps()
    {
        var error = TestSupport.RunFails(
            Program("1010 GOTO 1010"),
            new StringTerminal(),
            new InterpreterOptions { MaxSteps = 100 });
        Assert.Contains("step limit", error.Message);
    }

    [Fact]
    public void Goto1000RestartsThroughTheHeader()
    {
        var error = TestSupport.RunFails(
            Program("1010 GOTO 1000"),
            new StringTerminal(),
            new InterpreterOptions { MaxSteps = 100 });
        Assert.Contains("step limit", error.Message);
    }

    [Fact]
    public void FallingOffTheEndFinishesTheProgram()
    {
        var output = Run("1010 PRINT \"ONCE\"", out var interpreter);
        Assert.Equal("ONCE\n", output);
        Assert.True(interpreter.IsFinished);
    }

    [Fact]
    public void DebuggerCanEvaluateExpressionsAtABreakpoint()
    {
        Value? captured = null;
        BasicRuntimeException? failure = null;
        var hook = new ActionHook((interpreter, line) =>
        {
            if (line != 1020)
            {
                return;
            }

            captured = interpreter.EvaluateExpression("A * 2");
            try
            {
                interpreter.EvaluateExpression("1 +");
            }
            catch (BasicRuntimeException exception)
            {
                failure = exception;
            }
        });

        var terminal = new StringTerminal();
        var source = Program(
            "1010 A = 21",
            "1020 PRINT A");
        var interpreter = new Interpreter(TestSupport.Program(source), terminal, new InterpreterOptions(), hook);
        interpreter.Run();

        Assert.Equal(42, captured!.Value.Number);
        Assert.NotNull(failure);
        Assert.Contains("Invalid expression", failure!.Message);
    }

    [Fact]
    public void DebuggerCanInspectStateAndCallStack()
    {
        IReadOnlyDictionary<string, Value>? variables = null;
        IReadOnlyDictionary<string, BasicArray>? arrays = null;
        IReadOnlyList<CallStackFrame>? stack = null;
        var hook = new ActionHook((interpreter, line) =>
        {
            if (line != 1060)
            {
                return;
            }

            variables = interpreter.Variables;
            arrays = interpreter.Arrays;
            stack = interpreter.GetCallStack();
        });

        var source = Program(
            "1010 GOSUB 1050",
            "1020 GOTO 950",
            "1030 END",
            "1050 DIM A(1)",
            "1060 A(0) = 3",
            "1070 RETURN");
        var interpreter = new Interpreter(TestSupport.Program(source), new StringTerminal(), new InterpreterOptions(), hook);
        interpreter.Run();

        Assert.NotNull(variables);
        Assert.NotNull(arrays);
        Assert.True(arrays!.ContainsKey("A"));
        Assert.Single(stack!);
        Assert.Equal(1010, stack![0].CallerLine);
        Assert.Equal(1050, stack[0].TargetLine);
    }

    [Fact]
    public void ArrayHelpersExposeContents()
    {
        var array = new BasicArray(false, [2, 3]);
        array.Set([1, 2], Value.FromNumber(9), 1);
        Assert.Equal(6, array.TotalLength);
        Assert.Equal(2, array.Rank);
        Assert.Equal(3, array.GetLength(1));
        Assert.Equal(9, array.GetByOffset(5).Number);
        Assert.Equal("1,2", array.GetIndexText(5));
        Assert.Equal("0,0", array.GetIndexText(0));
        Assert.Equal(0, array.Get([0, 0], 1).Number);
        Assert.Throws<BasicRuntimeException>(() => array.Get([0], 1));
        Assert.Throws<BasicRuntimeException>(() => array.Get([2, 0], 1));
        Assert.Throws<BasicRuntimeException>(() => array.Set([0, 0], Value.FromText("X"), 1));
    }

    [Fact]
    public void StringConcatenationHonoursThe255CharacterLimit()
    {
        var longLiteral = new string('A', 255);
        var source = "1000 A=1000: GOTO 20: REM T\n" +
                     "1010 A$ = \"" + longLiteral + "\"\n" +
                     "1020 A$ = A$ + \"B\"\n" +
                     "1030 GOTO 950";
        Assert.Contains("255", TestSupport.RunFails(source).Message);
    }

    private sealed class ActionHook(Action<Interpreter, int> action) : IExecutionHook
    {
        public void BeforeStatement(Interpreter interpreter, int lineNumber, int statementIndex) =>
            action(interpreter, lineNumber);
    }
}
