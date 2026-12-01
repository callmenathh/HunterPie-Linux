namespace HunterPie.Core.Domain.Process.Service;

public interface IProcessAttachStrategy : IGameWatcher
{
    public bool CanAttach(GameProcessInfo info);

    public void SetStatus(ProcessStatus status);
}