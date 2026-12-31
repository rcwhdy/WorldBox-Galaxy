using System;
namespace Galaxy
{
    // Pixel coordinates grow upward from the lot foundation.
    internal sealed class HabitatArt
    {
        readonly char[,] px=new char[40,56];
        int top;
        static int Clamp(int a,int b){return Math.Max(0,Math.Min(a,b));}
        void Rect(int x,int y,int w,int h,char c)
        {
            for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++){
                px[i,j]=c;
                top=Math.Max(top,j);
            }
        }
        void Panel(int x,int y,int w,int h,char wall)
        {
            if(w>=12 && y+h+3<px.GetLength(1)){
                Rect(x+1,y+h,w-2,2,'M');
                Rect(x+2,y+h+2,w-4,1,'Q');
                Rect(x+3,y+h+3,w-6,1,'P');
                Rect(x+3,y+h+1,w/3,1,'H');
            }
            Rect(x,y,w,h,wall);
            Rect(x+w-3,y,3,h,'V');
            Rect(x,y+h-1,w-1,1,'P');
            Rect(x,y,w,1,'H');
        }
        void Solar(int x,int y,int cols)
        {
            Rect(x+cols*2-1,y,2,5,'H');
            Rect(x,y+4,cols*4+1,7,'V');
            for(int i=0;i<cols;i++)for(int j=0;j<2;j++){
                Rect(x+1+i*4,y+5+j*3,3,2,'D');
                Rect(x+1+i*4,y+6+j*3,3,1,'H');
            }
            Rect(x,y+11,cols*4+1,1,'I');
        }
        void Dome(int x,int y,int r,int h,bool glass)
        {
            for(int j=0;j<h;j++){
                double q=(j+.5)/h;
                int w=(int)Math.Round(r*Math.Sqrt(1-q*q));
                for(int i=-w;i<=w;i++){
                    double u=(double)i/w;
                    char c=u>.72?'V':u>.3?'M':(q>.68||u<-.35)?'P':'Q';
                    if(glass)c=u>.6?'D':u>.1?'H':u<-.55?'J':'F';
                    if(j>0 && j<h-2 && (Math.Abs(i)==(int)(w*.52) || i==0))c=glass?'M':'J';
                    if(j==h/2 && glass)c='M';
                    Rect(x+i,y+j,1,1,c);
                }
            }
            Rect(x-r,y,2*r+1,1,'H');
            Rect(x-r+1,y+1,2*r-1,1,glass?'L':'M');
        }
        void Band(int x,int y,int w,int seed)
        {
            Rect(x,y,w,3,'H');Rect(x,y,w,1,'2');
            for(int i=1;i<w-2;i+=4)
                Rect(x+i,y+1,2,1,((seed+i)%3==0)?'Y':'I');
        }
        void Hatch(int x,int y,char trim)
        {
            Panel(x-4,y+1,9,7,'Q');
            Rect(x-3,y+7,7,1,'0');Rect(x-3,y+6,7,1,'2');
            Rect(x-2,y+1,5,5,'D');
            Rect(x-1,y+1,3,4,'V');Rect(x-1,y+4,3,1,'Y');
            Rect(x-3,y,7,1,'M');Rect(x-2,y+1,5,1,'J');
        }
        void Tanks(int x,int y,int count)
        {
            for(int i=0;i<count;i++){
                int a=x+5*i;
                Rect(a+1,y,3,10,'M');Rect(a,y+1,5,8,'V');
                Rect(a,y+2,3,7,'Q');Rect(a+1,y+3,1,6,'P');
                Rect(a,y+6,5,1,'H');Rect(a+2,y+10,1,1,'D');
            }
        }
        void Deck(int x,int y,int width,int levels,int v)
        {
            for(int i=0;i<levels;i++){
                Panel(x,y+i*6,width,7,'M');
                Band(x+1,y+i*6+2,width-4,v+i);
                Rect(x+1,y+i*6+5,width-3,1,i%2==0?'P':'J');
            }
        }
        void Build(string planet,int stage,int v)
        {
            int size=(v>>1)%4;
            int levels=stage==5?3+size:stage>=3?2:1;
            int x=18+size;
            if(planet=="venus")levels=Math.Min(5,levels);
            int y=4+6*levels;
            Rect(4,2,32,2,'H');Rect(6,4,28,1,'M');Rect(8,1,23,1,'V');
            if(planet=="mars"){
                // Low pressure vaults protected by stepped regolith berms.
                int h=4+levels*4;
                for(int j=0;j<h;j++){
                    int inset=Clamp(j/2,6);
                    Rect(3+inset,3+j,34-2*inset,1,j%3==2?'t':'a');
                    Rect(33-inset,3+j,4,1,'r');
                }
                Panel(9,h-1,22,8,'w');Band(10,h+1,19,v);
                for(int j=0;j<4;j++)Rect(8+j,h+6+j,24-2*j,1,j<2?'R':'t');
                for(int k=12;k<30;k+=5)Rect(k,h+5,1,5,'s');
                Solar(4,h+5,2+size%2);
                Rect(13,3,14,h-1,'r');Rect(15,3,10,h-1,'S');
                for(int deck=9;deck<h;deck+=4){
                    Rect(14,deck,12,1,'t');
                    Band(16,deck+1,8,v+deck);
                }
                if((v&16)!=0)Tanks(3,3,1);
                Hatch(20,0,'o');
                for(int i=0;i<3;i++)Rect(25+i,4+i*2,7,1,'o');
                return;
            }
            if(planet=="venus"){
                // Tall heat exchangers on insulated supports.
                for(int i=6;i<36;i+=8){Rect(i,3,4,9,'H');Rect(i,3,1,9,'s');}
                Deck(7,10,26,levels,v);
                for(int i=0;i<3;i++){
                    int a=7+i*10,h=7+(i==1?size+3:((v>>(i+2))%4));
                    Panel(a,y+6,6,h,'s');
                    for(int j=1;j<h;j+=2)Rect(a-1,y+6+j,8,1,'a');
                    Rect(a,y+6+h,6,1,'W');
                }
                Rect(4,9,32,2,'t');Rect(6,11,28,1,'W');
                Tanks(2,3,1);Rect(16,3,8,9,'V');Hatch(20,0,'Y');
                return;
            }
            Deck(8,4,24,levels,v);
            if(planet=="mercury"){
                // A detached reflective canopy with a deep shaded air gap.
                Rect(9,y,2,7,'H');Rect(29,y,2,7,'H');
                for(int j=0;j<6;j++){
                    int a=j<3?2-j:j-2;
                    Rect(a,y+5+j,40-2*a,1,j==0?'V':j==1?'M':'P');
                }
                for(int i=6;i<36;i+=7)Rect(i,y+7,1,4,'J');
                Rect(4,y+11,32,1,'Q');
                if((v&8)!=0)Solar(12,y+4,3);
                Tanks(2,3,1+size%2);Tanks(32,3,1);
                Hatch(x,0,'H');
                return;
            }
            // Vacuum habitat: pressure vessel, service manifold, radiator and lock.
            bool glass=stage==5 || (v&8)!=0;
            if((v&16)==0){
                Dome(x,y,10+size,8+size,glass);
                Solar(1,y-3,2);
            }else{
                Dome(14,y,8,7+size,false);
                Dome(27,y,6,6,glass);
                Solar(22,y+4,3);
            }
            int mast=12+size;
            Rect(mast,y+4,1,8+v%4,'V');Rect(mast,y+12+v%4,1,1,'Y');
            Rect(3,4,2,5,'J');Rect(3,8,6,1,'I');
            Tanks(29,3,1+size%2);
            Rect(6,4,22,2,'V');Rect(6,5,22,1,'I');
            if(stage>=4)Rect(7,4,18,1,'L');
            Hatch(x,0,'F');
        }
        void Utility(string planet,bool depot,int v)
        {
            bool dust=planet=="mars",hot=planet=="venus",shade=planet=="mercury";
            char wall=dust?'t':hot?'s':'Q',accent='1';
            if(depot){
                // Recessed load lock, ribs, pallet rail and a small crane.
                Rect(2,1,36,3,'H');Rect(3,3,34,1,'J');
                Panel(4,4,32,13,wall);
                for(int j=0;j<4;j++)Rect(4+j,16+j,32-j*2,1,j==3?'P':wall);
                for(int i=7;i<34;i+=6)Rect(i,15,1,5,'V');
                Rect(5,12,30,2,accent);
                Rect(11,3,18,12,'V');Rect(12,3,16,11,'D');
                for(int j=0;j<4;j++)Rect(13,4+2*j,14,1,'H');
                Rect(12,13,16,1,'2');Rect(18,12,4,1,'Y');
                for(int i=0;i<3;i++){
                    Rect(12-i,2-i,16+i*2,1,'M');
                    Rect(13-i,2-i,2,1,'Y');Rect(25+i,2-i,2,1,'Y');
                }
                for(int i=0;i<2;i++){
                    int x=i==0?6:30;
                    Panel(x,5,4,6,'M');Rect(x+1,9,2,1,'L');
                }
                if(dust){for(int i=0;i<4;i++){Rect(i,2+i*2,6,2,'a');Rect(34-i,2+i*2,6,2,'o');}}
                if(shade){Rect(2,21,36,2,'P');Rect(4,20,32,1,'V');}
                else if(hot){for(int i=0;i<3;i++){Panel(7+10*i,19,6,6,'M');Rect(6+10*i,24,8,2,'t');}}
                else{
                    Rect(28,17,2,10,'V');Rect(17,26,14,1,'P');Rect(17,25,12,1,'H');
                    Rect(19,22,1,3,'D');Rect(19,21,2,1,'Y');
                    if((v&2)==0)Tanks(3,14,1);
                }
            }else{
                // Sealed power core. Warm bands keep the old gathering point readable.
                Rect(5,1,30,3,'V');Rect(7,3,26,1,'P');
                Panel(9,4,22,5,'M');Rect(11,5,18,1,accent);
                Panel(13,8,14,14,'H');
                for(int x=15;x<26;x+=4){
                    Rect(x,9,2,12,'o');Rect(x,11,2,8,'Y');Rect(x,13,1,5,'W');
                }
                for(int y=10;y<=20;y+=5)Rect(12,y,16,1,'V');
                Panel(11,21,18,3,wall);
                Dome(20,24,7,4,false);
                for(int i=0;i<2;i++){
                    int x=i==0?6:29;
                    Rect(x,6,5,12,'D');
                    for(int j=0;j<6;j++)Rect(x-1,7+2*j,7,1,hot?'t':'J');
                    Rect(x+1,18,3,1,accent);
                }
                if(dust)Rect(8,22,24,2,'R');
                else if(shade){Rect(4,28,32,2,'P');Rect(5,27,30,1,'V');}
                else if(hot){Tanks(1,4,1);Tanks(34,4,1);}
                else{Rect(11,18,1,11,'M');Rect(11,29,1,1,'L');}
                Rect(17,2,6,3,'H');Rect(18,3,4,1,'L');
            }
        }
        internal static string[] Generate(string planet,int stage,int variant,string kind="type_house")
        {
            var h=new HabitatArt();
            if(kind=="type_stockpile" || kind=="type_bonfire")h.Utility(planet,kind=="type_stockpile",variant);
            else h.Build(planet,stage,variant);
            var rows=new string[h.top+1];
            for(int y=0;y<=h.top;y++){
                char[] row=new char[40];
                for(int i=0;i<40;i++){
                    char c=h.px[(variant&1)==0?i:39-i,y];
                    row[i]=c==0?'.':c;
                }
                rows[h.top-y]=new string(row);
            }
            return rows;
        }
    }
}



