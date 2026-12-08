namespace FanControl.App;

internal sealed partial class MainForm
{
    /// <summary>PL 硬件操作放到后台线程（SAFETY §4 禁止 UI 线程写硬件），完成后切回 UI 更新。</summary>
    private void RunPower(string name, Func<string> work, Action? after)
    {
        if (_powerBusy)
        {
            AddLog("PL 操作进行中，请稍候");
            return;
        }

        _powerBusy = true;
        SetPowerEnabled(false);
        _plState.Text = name + "…";
        _plState.Visible = true;

        Task.Run(() =>
        {
            string text;
            try
            {
                text = work();
            }
            catch (Exception ex)
            {
                text = name + "异常：" + ex.Message;
            }

            void Complete()
            {
                if (IsDisposed)
                {
                    return;
                }

                _powerBusy = false;
                SetPowerEnabled(true);
                after?.Invoke();
                _plState.Text = text;
                AddLog(text);
                RefreshLive();
            }

            if (IsDisposed)
            {
                return;
            }

            if (IsHandleCreated)
            {
                try
                {
                    BeginInvoke(Complete);
                }
                catch (InvalidOperationException)
                {
                    // 窗口在操作期间销毁，丢弃结果
                }
            }
            else
            {
                Complete();
            }
        });
    }

    private void SetPowerEnabled(bool enabled)
    {
        _plRead.Enabled = enabled;
        _plApply.Enabled = enabled;
        _plLock.Enabled = enabled;
    }
}
