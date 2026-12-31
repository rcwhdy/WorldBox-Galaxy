using System;

namespace Galaxy
{
    // Fusion-era silhouettes are assembled from tapered piers, glazed decks and
    // projected annuli. Draw in depth order so the centre of each ring stays open.
    internal sealed partial class BuildingArt
    {
        private void Line(int x,int y,int u,int v,char color)
        {
            int steps=Math.Max(Math.Abs(u-x),Math.Abs(v-y));
            for(int i=0;i<=steps;i++)
            {
                double t=i/(double)Math.Max(1,steps);
                Dot(x+(int)Math.Round((u-x)*t),y+(int)Math.Round((v-y)*t),color);
            }
        }

        private void Halo(int cx,int cy,int rx,int ry,double tilt,int depth)
        {
            for(int layer=0;layer<=depth;layer++)
            for(int i=-rx;i<=rx;i++)
            {
                int offset=(int)Math.Round(i*tilt);
                for(int j=-ry;j<=ry;j++)
                {
                    double ellipse=i*i/(double)(rx*rx)+j*j/(double)(ry*ry);
                    double inner=i*i/(double)((rx-4)*(rx-4))+j*j/(double)((ry-3)*(ry-3));
                    if(ellipse>1.08 || inner<1) continue;
                    int y=cy+j+offset+layer;
                    char shade;
                    if(layer<depth)
                    {
                        shade=layer==0?'D':i%4==0?'H':'D';
                        if(layer==1 && i%3!=0) shade=j<0?'L':'F';
                    }
                    else
                    {
                        shade=i<0?'P':'Q';
                        if(ellipse>.9) shade=j>0?'P':'V';
                        if(inner<1.42) shade=j>0?'F':'D';
                        if((i+j*2)%17==0 && ellipse<.94) shade='M';
                    }
                    Dot(cx+i,y,shade);
                }
            }
        }

        // A slab with a sloping shear wall, ribbed service side and lit floors.
        private void Pier(int x,int y,int w,int h,int lean,int taper,bool lit)
        {
            for(int j=0;j<h;j++)
            {
                int l=x+lean*j/(h-1), span=w-taper*j/(h-1);
                int right=l+span-1;
                Fill(l,y+j,span,1,j==h-1?'P':'H');
                if(j==0 || j==h-1) continue;
                Fill(l+1,y+j,span-2,1,lit?'Q':'M');
                int cut=right-Math.Max(2,span/3);
                Fill(cut,y+j,right-cut,1,lit?'V':'H');
                Dot(l+1,y+j,lit?'P':'Q');
                if(j%3==1 && j<h-3)
                {
                    // Keep the original random sequence so facade changes
                    // do not shuffle the skyline of an existing city.
                    for(int k=l+3;k<cut;k+=2)
                    {
                        char window=Roll(5)<2?'Y':Pick("HVF");
                        if(k>=cut-3) Dot(k,y+j,window);
                    }
                    if(span>9) Dot(right-1,y+j,Roll(3)==0?'Y':'H');
                }
                if(lit && span>6) Dot(cut,y+j,j%8==0?'L':'1');
                if(j==h-2) Fill(l+1,y+j,span-2,1,'I');
            }
        }

        private void Deck(int x,int y,int width,int height,bool bright)
        {
            // Recessed roof behind the bright front lip.
            int cap=y+height-1;
            if(cap+3<Height){
                Fill(x+1,cap+1,width-2,1,'M');
                Fill(x+2,cap+2,width-4,1,'Q');
                Fill(x+3,cap+3,width-6,1,'P');
                if(width>=15) Fill(x+4,cap+2,width/3,1,'J');
            }
            for(int j=0;j<height;j++)
            {
                int step=j>height-3?1:j==0?2:0;
                Fill(x+step,y+j,width-step*2,1,j==0?'D':j==height-1?'P':'V');
                if(j==0 || j==height-1) continue;
                Fill(x+step+1,y+j,width-step*2-2,1,j==height-2?'Q':'M');
                if(j==height-3)
                {
                    Fill(x+2,y+j,width-4,1,'D');
                    for(int i=3;i<width-2;i++)
                        if(i%5!=0) {
                            Roll(5); // Preserve the plan sequence across saves.
                            Dot(x+i,y+j,bright?'L':'Y');
                        } else Dot(x+i,y+j,'H');
                }
                if(j==1) Fill(x+2,y+j,width-4,1,'2');
            }
        }

        private void Beacon(int x,int y,int h)
        {
            Line(x,y,x,y+h,'F');
            Line(x+1,y,x+1,y+h-2,'L');
            Dot(x,y+h,'I');
            Dot(x-1,y+h-1,'F');
            Dot(x+1,y+h-1,'F');
        }

        private static readonly int[] ResidentialPlans = {7,8,3,4,8,7,2};

        // Preserve the plan and its RNG. Fine courses use bottom-relative
        // coordinates so changing tower height never shifts podium details.
        internal const int FusionDensity=2;
        private static string[] DetailFusion(string[] plan,int variant,string kind)
        {
            int w=plan[0].Length,h=plan.Length;
            var rows=new string[h*FusionDensity];
            var line=new char[w*FusionDensity];
            for(int y=0;y<h;y++)
            for(int v=0;v<FusionDensity;v++)
            {
                for(int x=0;x<w;x++)
                {
                    char c=plan[y][x], left=x>0?plan[y][x-1]:'.', right=x+1<w?plan[y][x+1]:'.';
                    char up=y>0?plan[y-1][x]:'.', down=y+1<h?plan[y+1][x]:'.';
                    int floor=h-1-y;
                    for(int u=0;u<FusionDensity;u++)
                    {
                        char a=c;
                        switch(c)
                        {
                            case 'P':
                                if(v==1 && down!='P') a='Q';
                                if(v==1 && u==0 && left==c && right==c && (x+variant)%6==0) a='M';
                                break;
                            case 'Q': case 'M':
                                if(v==0 && (up=='D'||up=='H')) a=c=='Q'?'M':'V';
                                else if(u==1 && right!=c && right!='Q') a=c=='Q'?'M':'V';
                                else if(c=='M' && left==c && right==c && floor%5==2 && v==1 && (x+variant)%6<2) a='V';
                                break;
                            case 'H': case 'V':
                                if(u==0 && left!=c && down==c) a=c=='H'?'V':'M';
                                if(v==1 && up==c && down==c && floor%5==1 && (x+variant)%5==0) a='Y';
                                break;
                            case 'Y': case 'L':
                                if(v==1 && down!=c) a=c=='L'?'H':'V';
                                else if(c=='L' && (left==c || right==c)) a='I';
                                break;
                            case 'F':
                                if(u==0 && up==c && down==c) a='L';
                                break;
                            case 'c': case 'C':
                                if(floor%5==0 && v==1) a='V';
                                else if(c=='C' && u==0) a='I';
                                break;
                            case 'N':
                                if(v==0 && up!=c) a='M';
                                break;
                        }
                        // Round only the outside of a step, leaving thin aerials intact.
                        char side=u==0?left:right, vertical=v==0?up:down;
                        if(side=='.' && vertical=='.' && (u==0?right:left)!='.' && (v==0?down:up)!='.') a='.';
                        else if(side==vertical && side!='.' && c!='.' && side!=c && up!=down && left!=right) a=side;
                        line[x*FusionDensity+u]=a;
                    }
                }
                int z=2*(h-1-y)+1-v;
                if(z<15) Podium(line,z,variant,kind);
                rows[y*FusionDensity+v]=new string(line);
            }
            return rows;
        }

        // Recessed concourse, offset entrance and two stepped service wings.
        // Draw at final resolution so the cornice stays a single pixel deep.
        private static void Podium(char[] row,int z,int variant,string kind)
        {
            bool lab=kind=="galaxy_fusion_lab", plant=kind=="galaxy_food_synthesizer";
            bool home=kind=="type_house";
            int door=lab?40:plant?24+variant%7:home?46+variant%9:36+variant%9;
            int wing=lab?1:plant?0:home?2:variant%3;
            for(int x=0;x<row.Length;x++)
            {
                int edge=Math.Min(x,79-x);
                int roof=x<door?10+wing*2:14-wing*2;
                if(z<10) row[x]='.';
                if(edge<4+Math.Max(0,z-8)/2 || z>roof) continue;
                int d=Math.Abs(x-door);
                char a=z==0?'H':z==roof?'P':z>=roof-2?'Q':z==roof-3?'M':z>=4?'D':'V';
                if(z==roof-2 || z==roof-1) a=z==roof-1?'1':'3';
                if(z==roof-4 && x%8!=0) a=x<door?'J':'Y';
                if(z>=4 && z<roof-3 && x%8==0) a='H';
                if(edge<9) a=z==roof?'P':edge==4?'V':z>2?'M':'H';
                if(z>0 && z<=4 && edge>8) a=z==4?'Q':'M';
                if(d<=11 && z<=10) {
                    a=z==10?'P':z==9?'0':z==8?'2':z==7?'V':d>=9?'M':'D';
                    if(z>=2 && z<=5 && d<7) a=d%4==0?'H':z==5?'W':'Y';
                    if(z<=1) a=z==0?'V':'I';
                }
                if(plant && x>=42 && x<69 && z<=8) {
                    int bay=(x-42)%9;
                    a=z==8?'P':z==7?'M':bay<2?'V':z==6?'Y':z%2==0?'H':'D';
                }
                if(lab && d>=14 && d<26 && z>=2 && z<=9)
                    a=z==9?'I':z==8?'F':d%3==0?'V':'H';
                if(home && x<door-12 && z>=3 && z<=8)
                    a=z==8?'P':z>=6?'Q':x%6==0?'H':z==5?'Y':'V';
                if(home && edge<8 && z<=4) a='.';
                if(lab && d<=6 && z>=2 && z<=5 && d%4!=0) a=z==5?'I':'L';
                row[x]=a;
            }
        }

        private void Fusion(string kind)
        {
            int n=Roll(4);
            int crest=25+Roll(7);
            int lean=Roll(3)-1;
            bool home=kind=="type_house";
            int plan=kind=="galaxy_food_synthesizer"?11:home ? ResidentialPlans[Roll(ResidentialPlans.Length)] :
                kind=="type_hall"?(n==0?0:9) : kind=="type_temple"?(n==0?1:10) :
                kind=="type_watch_tower"?2 : kind=="type_library"?3 :
                kind=="type_market"?5 : kind=="galaxy_fusion_lab"?6 : 4;
            int foot=3+Roll(4);
            // Rear support lattice and maintenance bays.
            Pier(foot+1,1,9,9+n*2,2,2,false);
            Pier(25,1,9,11+Roll(6),-2,2,false);
            switch(plan)
            {
                case 0: // tilted orbital concourse
                    Pier(7,2,10,20,5,4,true);
                    Pier(24,2,9,22,-4,2,false);
                    for(int i=0;i<3;i++) Line(8+i,7,22+i,22,'H');
                    Deck(7,15,26,5,true);
                    Halo(19,23+n,16+Roll(3),6+Roll(2),-.21-.04*Roll(4),3);
                    if(!home) Beacon(19,19+n,15+Roll(5));
                    break;
                case 1: // upright gate; separate buttresses leave the sky visible
                    Halo(19,19+n,11+Roll(5),15+Roll(2),lean*.16,2);
                    Pier(4,2,9,12+n,2,4,false);
                    Pier(27,2,8,14+Roll(6),-2,3,true);
                    Deck(11,7,18,5,false);
                    if(!home) Beacon(19,10,15+n);
                    break;
                case 2: // stacked observation platforms
                    Pier(12,2,15,crest+3,lean*3,7,true);
                    Pier(20,1,10,crest-4,-2,6,false);
                    Deck(7,crest-6,26,6,true);
                    Deck(11,crest,16,5,false);
                    Beacon(16+lean*3,crest+1,7+Roll(4));
                    break;
                case 3: // twin spires bridged by a suspended gallery
                    Pier(6,2,11,crest+n,2,4,true);
                    int rightHeight=crest-5+Roll(9);
                    Pier(23,2,11,rightHeight,-2,3,true);
                    for(int j=0;j<3;j++) Line(13,crest-2-j*2,25,17-j,'H');
                    Deck(9,15+n,22,6,true);
                    Deck(6,crest-3,12,5,false);
                    if(!home) Beacon(26,rightHeight+1,7);
                    break;
                case 4: // heavy stepped megablock
                    Pier(10,1,18,crest+2,5,7,true);
                    Pier(20,2,13,crest-6,3,3,false);
                    for(int j=0;j<3;j++)
                    {
                        Deck(4+3*j,8+j*5,31-4*j,6,j==1);
                        Line(4+j,4,17+j,crest+1,j==1?'I':'H');
                    }
                    if(!home) { Beacon(19,crest,7); Beacon(24,crest,4); }
                    break;
                case 5: // commercial arcade
                    Pier(12,1,18,17+n,0,3,false);
                    for(int j=0;j<3;j++) {
                        int x=5+j*10;
                        Pier(x,11,9,9+Roll(7),lean,2,j==1);
                        Deck(x-1,16+n,11,5,j!=1);
                    }
                    Deck(3,9,34,6,true);
                    for(int x=6;x<=34;x+=7) Fill(x,5,2,5,Pick("JYI"));
                    break;
                case 8: // staggered residential slabs
                    for(int i=0;i<3;i++) {
                        int h=12+Roll(10)+(i==n?9:0);
                        Pier(4+i*10,2,11,h,lean,1,i!=1);
                        Deck(3+i*10,h,13,5,i==n);
                    }
                    break;
                case 7: // cantilevered apartments
                    Pier(11,2,17,crest,lean,4,true);
                    for(int i=0;i<4;i++)
                        Deck((i%2==0?4:12)+lean,8+i*6,23,6,i==n);
                    break;
                case 9: // civic crown
                    Pier(9,2,22,crest+4,4,8,true);
                    for(int i=0;i<3;i++)
                        Deck(4+i*3,crest-10+i*5,32-i*6,6,i==1);
                    Beacon(19,crest+4,7);
                    break;
                case 10: // faceted cathedral
                    for(int i=-2;i<=2;i++){
                        int h=crest+4-Math.Abs(i)*(5+n);
                        Pier(16+i*6,3,8,h,-i,3,true);
                        Beacon(19+i*5,h+2,5);
                    }
                    break;
                case 11: // synthesis vats and a glazed processing hall
                    for(int i=0;i<3;i++)
                    {
                        int x=5+i*10,h=17+Roll(6)+(i==1?6:0);
                        Pier(x,3,10,h,0,1,true);
                        Deck(x-1,h,12,5,true);
                        Fill(x+3,11,3,h-12,'c');
                        Fill(x+4,12,1,h-14,'C');
                        Fill(x+2,h-1,5,1,'Y');
                    }
                    Deck(3,6,34,6,false);
                    break;
                case 6: // reactor core and two magnetic containment rings
                    Pier(13,2,14,26+n,1,3,true);
                    Halo(19,12+n,17,5,-.12,2);
                    Halo(19,24+n,15,6,.19,3);
                    Beacon(19,15,21+n);
                    break;
            }
            // A continuous podium ties the tower to the utility decks.
            Deck(2,2,36,6,true);
            for(int side=0;side<2;side++)
            {
                int baseX=side==0?2:32;
                Pier(baseX,1,6,9+n,side==0?2:-2,1,false);
                Fill(baseX+1,3,4,1,side==0?'Y':'L');
            }
            // Ground-level service buildings and an amber entrance keep the
            // perceived scale of a 40-pixel lot consistent across silhouettes.
            Deck(foot-1,1,40-2*foot+2,6,false);
            if(plan!=5) Deck(3+Roll(4),5,10+Roll(5),5,n%2==0);
            if(n>0) Deck(23,4,10+Roll(4),5,false);
            Fill(foot-1,0,42-2*foot,1,'D');
            int door=15+Roll(6);
            Fill(door,0,6,5,'k'); Fill(door+1,1,4,3,'N');
            Fill(door+1,1,4,2,'Y'); Dot(door+3,1,'I');
            Fill(door-1,0,8,1,'H');
        }
    }
}
