namespace HeadMetrics.Configuration
{
    // BSIPA generates a subclass that persists virtual property changes.
    public class PluginConfig
    {
        public virtual bool Enabled { get; set; } = true;
        public virtual bool ShowPanel { get; set; } = true;
        public virtual bool SaveResults { get; set; } = true;
        public virtual float PanelOffsetX { get; set; }
        public virtual float PanelOffsetY { get; set; }
        public virtual float PanelOffsetZ { get; set; }
        public virtual float PanelScale { get; set; } = 1f;
    }
}
