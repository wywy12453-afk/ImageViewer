using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Globalization;
using System.IO;

partial class Viewer {
    sealed class MemorySettings:Form{
        static readonly Color Panel=Color.FromArgb(25,29,32),Field=Color.FromArgb(16,20,22),
            Ink=Color.FromArgb(240,244,244),Muted=Color.FromArgb(170,181,187),
            Line=Color.FromArgb(64,73,78),Mint=Color.FromArgb(129,230,201),Warning=Color.FromArgb(255,152,137);
        readonly float dpi;
        readonly Font title,body,number;
        readonly Timer refresh=new Timer{Interval=1000};
        internal readonly TextBox input;
        internal readonly ScaleBar bar;
        internal readonly Button save,reset,background,association;
        readonly Button browse,defaultCache;
        readonly Label cacheName;
        readonly ToolTip tips=new ToolTip();
        string usage,cachePath,initialPath,cacheSize;
        bool resident,registered;
        decimal initialMemory;
        bool valid;
        int Px(double value){return (int)Math.Round(value*dpi);}
        Rectangle Box(int x,int y,int width,int height){return new Rectangle(Px(x),Px(y),Px(width),Px(height));}
        internal MemorySettings(){
            using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96f;
            AutoScaleMode=AutoScaleMode.None;
            Text="ImageViewer · 设置";
            Icon=Icon.ExtractAssociatedIcon(Entry.Exe);
            FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterScreen;
            MinimizeBox=MaximizeBox=false;DoubleBuffered=true;
            ClientSize=new Size(Px(452),Px(508));BackColor=Panel;ForeColor=Ink;
            title=new Font("Microsoft YaHei UI",20*dpi,FontStyle.Bold,GraphicsUnit.Pixel);
            body=new Font("Microsoft YaHei UI",13*dpi,FontStyle.Regular,GraphicsUnit.Pixel);
            number=new Font("Segoe UI Semibold",20*dpi,FontStyle.Regular,GraphicsUnit.Pixel);
            Font=body;
            input=new TextBox{BorderStyle=BorderStyle.None,TextAlign=HorizontalAlignment.Center,Font=number,
                BackColor=Field,ForeColor=Ink,MaxLength=16,AccessibleName="内存上限，单位 GB",TabIndex=1};
            input.Width=Px(84);input.Location=new Point(Px(293),Px(47)-input.PreferredHeight/2);
            bar=new ScaleBar(this){Bounds=Box(17,87,418,62),TabIndex=0};
            cacheName=new Label{Bounds=Box(36,229,272,29),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,BackColor=Field,ForeColor=Ink,UseMnemonic=false,AccessibleName="缓存目录"};
            browse=new ActionButton(this,"更改位置",1){Bounds=Box(326,225,98,37),TabIndex=2};
            defaultCache=new ActionButton(this,"恢复默认位置",0){Bounds=Box(323,190,108,30),TabIndex=3};
            background=new ActionButton(this,"启动后台",1){Bounds=Box(326,316,98,36),TabIndex=4};
            association=new ActionButton(this,"注册打开方式",1){Bounds=Box(305,372,119,36),TabIndex=5};
            save=new ActionButton(this,"保存",2){Bounds=Box(336,450,88,36),TabIndex=6};
            var cancel=new ActionButton(this,"取消",1){Bounds=Box(238,450,88,36),DialogResult=DialogResult.Cancel,TabIndex=7};
            reset=new ActionButton(this,"重置内存",0){Bounds=Box(17,450,82,36),TabIndex=8};
            Controls.AddRange(new Control[]{input,bar,cacheName,browse,defaultCache,background,association,save,cancel,reset});
            initialPath=CacheLocation.Read();SelectCache(initialPath);
            browse.Click+=(s,e)=>{
                using(var picker=new FolderBrowserDialog{Description="选择保存缓存的位置，程序会在其中使用 ImageViewerCache 子文件夹。",SelectedPath=Directory.Exists(cachePath)?cachePath:""}){
                    if(picker.ShowDialog(this)==DialogResult.OK)SelectCache(CacheLocation.Under(picker.SelectedPath));
                }
            };
            defaultCache.Click+=(s,e)=>SelectCache(CacheLocation.DefaultPath);
            background.Click+=async(s,e)=>{
                background.Enabled=false;
                try{
                    bool start=!Entry.Running();
                    Entry.SetBackground(start);
                    for(int i=0;i<40&&Entry.Running()!=start;i++)await System.Threading.Tasks.Task.Delay(75);
                    if(!IsDisposed&&Entry.Running()!=start)throw new IOException("后台状态尚未更新，请稍后重试。");
                }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message,"后台加速");}
                finally{if(!IsDisposed){background.Enabled=true;SyncActions();}}
            };
            association.Click+=(s,e)=>{
                try{Register(!Registered(),false);SyncActions();}
                catch(Exception ex){MessageBox.Show(this,ex.Message,"Windows 打开方式");}
            };
            SyncActions();
            input.TextChanged+=(s,e)=>{
                decimal gb;
                valid=decimal.TryParse(input.Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,out gb)&&ViewerMemory.Valid(gb);
                if(valid)bar.Value=gb;
                save.Enabled=valid;
                Invalidate(Box(20,19,414,63));bar.Invalidate();
            };
            input.Enter+=(s,e)=>{Invalidate();input.BeginInvoke(new Action(input.SelectAll));};
            input.Leave+=(s,e)=>Invalidate();
            reset.Click+=(s,e)=>{bar.ResetRange();SetValue(8);};
            save.Click+=(s,e)=>{
                if(!valid)return;
                try{
                    if(bar.Value!=initialMemory){ViewerMemory.Save(bar.Value);initialMemory=bar.Value;}
                    if(!CacheLocation.Equal(initialPath,cachePath)){
                        CacheLocation.Save(cachePath);Entry.RefreshCache();
                    }
                    DialogResult=DialogResult.OK;
                }catch(Exception ex){MessageBox.Show(this,ex.Message,"未能保存设置",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            };
            AcceptButton=save;CancelButton=cancel;
            initialMemory=ViewerMemory.CapGB();SetValue(initialMemory);ActiveControl=bar;
            refresh.Tick+=(s,e)=>UpdateUsage();UpdateUsage();refresh.Start();
        }
        internal async void SelectCache(string path){
            cachePath=path;cacheName.Text=path;tips.SetToolTip(cacheName,path);
            defaultCache.Enabled=!CacheLocation.Equal(path,CacheLocation.DefaultPath);
            cacheSize="";Invalidate(Box(100,191,210,29));
            try{
                long size=await System.Threading.Tasks.Task.Run(()=>CacheLocation.Size(path));
                if(!IsDisposed&&cachePath==path){
                    cacheSize=string.Format("约 {0:0.0} MiB",size/1048576.0);
                    Invalidate(Box(100,191,210,29));
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void SyncActions(){
            registered=Registered();resident=Entry.Running();
            background.Text=resident?"退出后台":"启动后台";
            association.Text=registered?"取消注册":"注册打开方式";
            Invalidate(Box(22,306,408,116));
        }
        protected override void OnHandleCreated(EventArgs e){
            base.OnHandleCreated(e);
            int dark=1,caption=Panel.R|(Panel.G<<8)|(Panel.B<<16);
            DwmSetWindowAttribute(Handle,20,ref dark,4);DwmSetWindowAttribute(Handle,35,ref caption,4);
        }
        void UpdateUsage(){
            long mib=ViewerMemory.UsageMiB()[0];
            usage=mib<0?"当前用量暂不可用":string.Format("当前已用 {0:0.00} GB",mib*1048576.0/1e9);
            Invalidate(Box(24,52,282,26));
        }
        void SetValue(decimal value){
            input.Text=Math.Max(1,value).ToString("0.##",CultureInfo.InvariantCulture);
        }
        static void LabelText(Graphics g,string text,Font font,Rectangle rect,Color color,bool center=false){
            TextRenderer.DrawText(g,text,font,rect,color,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|
                TextFormatFlags.VerticalCenter|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        static void Rounded(Graphics g,Rectangle r,int radius,Color color,Color edge,float weight){
            int d=radius*2;
            using(var path=new GraphicsPath()){
                path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
                path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                path.CloseFigure();
                using(var b=new SolidBrush(color))g.FillPath(b,path);
                if(edge!=Color.Empty)using(var p=new Pen(edge,weight))g.DrawPath(p,path);
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            LabelText(g,"内存上限",title,Box(28,19,258,32),Ink);
            LabelText(g,valid?usage:"至少 1 GB，最多两位小数",body,Box(28,53,250,24),valid?Muted:Warning);
            Rounded(g,Box(284,25,140,44),Px(9),Field,!valid?Warning:input.Focused?Mint:Line,dpi);
            LabelText(g,"GB",body,Box(379,25,35,44),Muted,true);
            LabelText(g,"窗口和后台按需共用，上限越低，预读的图片越少。",body,Box(28,148,396,23),Muted);
            LabelText(g,"缓存位置",body,Box(28,190,220,30),Ink);
            LabelText(g,cacheSize??"",body,Box(103,190,202,30),Muted);
            Rounded(g,Box(28,226,289,35),Px(8),Field,Line,dpi);
            LabelText(g,"保存并关闭所有看图窗口后生效，旧缓存保留。",body,Box(28,265,396,24),Muted);
            LabelText(g,"后台加速",body,Box(28,311,259,23),Ink);
            LabelText(g,resident?"正在运行，退出后保留已打开的图片":"未运行，启动可加快双击看图",body,Box(28,334,293,23),Muted);
            LabelText(g,"Windows 打开方式",body,Box(28,367,255,23),Ink);
            LabelText(g,registered?"已注册，取消注册会立即生效":"仅添加到候选列表，保留默认应用",body,Box(28,390,273,23),Muted);
            using(var p=new Pen(Color.FromArgb(51,58,61))){
                foreach(int y in new[]{182,299,430})g.DrawLine(p,0,Px(y),Width,Px(y));
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){refresh.Dispose();tips.Dispose();}
            base.Dispose(disposing);
            if(disposing){title.Dispose();number.Dispose();body.Dispose();}
        }
        internal sealed class ScaleBar:Control{
            readonly MemorySettings host;
            decimal current=8;
            int exponent=6;
            internal decimal Value{
                get{return current;}
                set{
                    current=value;
                    while((1L<<exponent)<value)exponent++;
                    Invalidate();
                }
            }
            internal void ResetRange(){exponent=6;Invalidate();}
            int Pad{get{return host.Px(16);}}
            int Position(decimal v){return Pad+(int)Math.Round((Width-2*Pad)*Math.Log((double)v,2)/exponent);}
            public ScaleBar(MemorySettings form){
                host=form;DoubleBuffered=true;TabStop=true;Cursor=Cursors.Hand;
                AccessibleRole=AccessibleRole.Slider;AccessibleName="内存上限，方向键每次调整 0.1 GB";
                GotFocus+=(s,e)=>Invalidate();LostFocus+=(s,e)=>Invalidate();
            }
            protected override bool IsInputKey(Keys key){
                return key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||key==Keys.Home||key==Keys.End||base.IsInputKey(key);
            }
            protected override void OnKeyDown(KeyEventArgs e){
                decimal v=Value;
                switch(e.KeyCode){
                    case Keys.Left:case Keys.Down:v-=.1M;break;
                    case Keys.Right:case Keys.Up:v+=.1M;break;
                    case Keys.Home:v=1;break;
                    case Keys.End:v=1L<<exponent;break;
                    default:base.OnKeyDown(e);return;
                }
                host.SetValue(v);e.Handled=true;
            }
            void Pick(int x){
                double power=Math.Min(1,Math.Max(0,(x-Pad)/(double)(Width-2*Pad)))*exponent;
                if(Math.Abs(power-Math.Round(power))*(Width-2*Pad)/exponent<host.Px(4))power=Math.Round(power);
                double gb=Math.Pow(2,power);
                host.SetValue((decimal)Math.Round(gb,gb<10?1:0));
            }
            protected override void OnMouseDown(MouseEventArgs e){
                base.OnMouseDown(e);
                if(e.Button==MouseButtons.Left){Focus();Capture=true;Pick(e.X);}
            }
            protected override void OnMouseMove(MouseEventArgs e){
                base.OnMouseMove(e);
                if(Capture&&e.Button==MouseButtons.Left)Pick(e.X);
            }
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Capture=false;}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                int x=Position(Value),y=host.Px(16);
                using(var p=new Pen(Line,host.Px(5))){
                    p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,Pad,y,Width-Pad,y);
                    p.Color=Mint;g.DrawLine(p,Pad,y,x,y);
                }
                for(int i=0;i<=exponent;i++){
                    int interval=(exponent+7)/8;
                    if(i!=0&&(exponent-i)%interval!=0)continue;
                    long mark=1L<<i;int point=Position(mark);
                    string label=mark<10000?mark.ToString():mark.ToString("0.#E0",CultureInfo.InvariantCulture);
                    LabelText(g,label,host.body,new Rectangle(point-Pad,host.Px(31),2*Pad,host.Px(23)),mark==Value?Mint:Muted,true);
                }
                int r=host.Px(8);
                if(Capture||(Focused&&ShowFocusCues)){
                    int halo=host.Px(14);
                    using(var b=new SolidBrush(Color.FromArgb(42,Mint)))g.FillEllipse(b,x-halo,y-halo,2*halo,2*halo);
                }
                using(var b=new SolidBrush(Mint))g.FillEllipse(b,x-r,y-r,r*2,r*2);
                using(var p=new Pen(Panel,host.Px(2)))g.DrawEllipse(p,x-r,y-r,r*2,r*2);
            }
        }
        sealed class ActionButton:Button{
            readonly MemorySettings host;
            readonly int style;
            bool over;
            public ActionButton(MemorySettings form,string label,int kind){
                host=form;style=kind;Text=label;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;
                FlatAppearance.BorderSize=0;DoubleBuffered=true;
                MouseEnter+=(s,e)=>{over=true;Invalidate();};
                MouseLeave+=(s,e)=>{over=false;Invalidate();};
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Panel);
                Color fill=style==2?(!Enabled?Line:over?Color.FromArgb(158,242,218):Mint):
                    over?Color.FromArgb(50,59,62):style==1?Color.FromArgb(36,42,46):Panel;
                Color edge=Focused&&ShowFocusCues?Ink:style==1?Line:Color.Empty;
                var rect=ClientRectangle;rect.Inflate(-host.Px(1),-host.Px(1));
                Rounded(g,rect,host.Px(8),fill,edge,host.dpi);
                LabelText(g,Text,host.body,ClientRectangle,!Enabled?Muted:style==2?Field:style==0&&!over?Muted:Ink,true);
            }
        }
    }
}
