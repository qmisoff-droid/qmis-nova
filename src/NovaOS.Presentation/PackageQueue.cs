namespace NovaOS.Presentation;

public enum PackageStage { Waiting, Running, Succeeded, Failed, Cancelled }

public static class PackageQueue
{
    public static async Task Run(string[] confirmed, Func<string,CancellationToken,Task> install,
        Action<string,PackageStage> update, CancellationToken token)
    {
        foreach(var id in confirmed)update(id,PackageStage.Waiting);
        foreach(var id in confirmed){
            token.ThrowIfCancellationRequested();
            update(id,PackageStage.Running);
            try{await install(id,token);}
            catch(OperationCanceledException){update(id,PackageStage.Cancelled);throw;}
            catch{update(id,PackageStage.Failed);throw;}
            // A cancellation request while a vendor installer was running does not undo its success.
            update(id,PackageStage.Succeeded);
        }
    }
}
