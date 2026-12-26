namespace MonoSandbox.Behaviours.UI
{
    public class Button : MenuButton
    {
        public int _pageIndex, _buttonIndex;

        protected override bool IsActive => _list.GetArray(_pageIndex)[_buttonIndex];
        protected override float Cooldown => 0.25f;

        protected override void Press()
        {
            bool wasOn = IsActive;
            _list.ClearMain();
            _list.PlayAudio(true);
            _list.GetArray(_pageIndex)[_buttonIndex] = !wasOn;
        }
    }
}
