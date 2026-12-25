namespace MonoSandbox.Behaviours.UI
{
    public class PageButton : MenuButton
    {
        public int _pageIndex;

        protected override bool IsActive => _list._currentPage == _pageIndex;
        protected override float Cooldown => 0.4f;

        protected override void Press()
        {
            if (IsActive) return;
            _list._currentPage = _pageIndex;
            _list.ClearMain();
            _list.PlayAudio(false);
        }
    }
}
