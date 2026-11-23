// Reads what stress_bench.cs left: "STATUS ..." while it runs, then the text report.
//   unity cmd --project-path <worktree> script eval --file Tools/PerfCheck/Bench/stress_bench_read.cs
var domain = System.AppDomain.CurrentDomain;
string status = domain.GetData("stress_status") as string ?? "never armed";
string result = domain.GetData("stress_result") as string;
bool over = status == "done" || status == "failed" || status == "aborted";
return result != null && over ? status + "\n" + result : "STATUS " + status;
