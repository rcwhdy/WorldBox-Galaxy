using System;
namespace Galaxy
{
    internal static class MilitaryPixels
    {
        // WorldBox mirrors the equipped hand with the actor. Its unflipped
        // weapon points left, whereas the inventory artwork points right.
        internal static string[] Hand(int era)
        {
            var rows=Draw(era,Arsenal.Weapon);
            for(int i=0;i<rows.Length;i++){
                var row=rows[i].ToCharArray();
                Array.Reverse(row);
                rows[i]=new string(row);
            }
            return rows;
        }

        // Locate the first non-transparent row above the bottom of the canvas.
        // Ground units turn about the centre of their wheels or track, not the barrel.
        internal static void Contact(string[] rows,out float center,out int bottom,out int width)
        {
            for(bottom=0;bottom<rows.Length;bottom++){
                var row=rows[rows.Length-1-bottom];
                int left=0,right=row.Length-1;
                while(left<=right && row[left]=='.') left++;
                if(left>right) continue;
                while(row[right]=='.') right--;
                width=right-left+1;
                center=left+width*.5f;
                return;
            }
            throw new InvalidOperationException("Missing vehicle footprint");
        }

        internal static string[] Draw(int era,int kind)
        {
            bool air=kind==3,early=era<=0;
            int w=kind<2?12:air?32:26,h=kind<2?12:air?21:16;
            var pix=new char[h][];
            for(int j=0;j<h;j++) pix[j]=new string('.',w).ToCharArray();
            Action<int,int,int,int,char> rect=(x,y,n,m,c)=>{
                for(int i=x;i<x+n;i++) for(int j=y;j<y+m;j++) pix[h-1-j][i]=c;
            };
            char paint=early?'a':era<=2?'g':era==3?'b':era==4?'V':'Q';
            char light=era>=4?'L':'Y';
            if(kind==0){
                if(early){
                    rect(1,5,9,1,era<0?'a':'M');rect(9,5,3,1,'P');rect(8,4,2,3,'s');
                    if(era==0) rect(3,3,1,5,'o');
                }else{
                    rect(0,4,4,2,era<=2?'a':'D');rect(3,5,7,2,paint);rect(8,6,4,1,'n');
                    rect(5,3,1,2,'d');if(era>=3) rect(7,3,2,2,'H');
                    if(era>=4) rect(4,6,5,1,'L');
                }
                if(era==1){rect(3,6,2,2,'o');rect(6,6,6,1,'s');}
                if(era==2){rect(4,6,7,1,'M');rect(6,7,2,1,'d');}
                if(era==3){rect(4,6,5,1,'M');rect(5,7,3,1,'D');rect(7,2,2,2,'H');}
                if(era==4){rect(9,5,3,1,'I');rect(5,7,3,1,'V');}
                if(era==5){rect(8,4,3,4,'Q');rect(8,6,4,1,'F');rect(5,5,3,1,'I');}
            }else if(kind==1){
                rect(2,2,8,8,paint);rect(1,7,10,3,'H');rect(4,9,4,2,'.');
                rect(3,4,6,4,paint);rect(3,7,6,1,'s');rect(5,2,2,5,light);
                if(era<0){rect(1,8,10,1,'o');rect(4,3,4,1,'r');rect(2,5,8,1,'o');}
                if(era==0){
                    rect(1,3,10,6,'V');
                    for(int i=1;i<11;i++) for(int j=3;j<9;j++) if((i+j)%2==0) rect(i,j,1,1,'M');
                    rect(2,3,8,1,'r');rect(5,3,2,1,'Y');
                }
                if(era==1){rect(2,4,8,5,'M');rect(3,8,6,1,'I');rect(5,4,1,4,'s');rect(1,7,2,3,'V');rect(9,7,2,3,'V');}
                if(era==2){rect(2,4,8,4,'S');rect(2,6,8,1,'M');rect(4,2,4,1,'D');}
                if(era==3){rect(2,3,8,6,'B');for(int i=2;i<10;i+=3) rect(i,3,2,3,'V');rect(4,7,4,1,'s');}
                if(era>=4){rect(0,6,3,4,paint);rect(9,6,3,4,paint);rect(3,3,6,2,'H');rect(4,6,4,2,'F');rect(5,6,2,2,'L');}
                if(era==5){rect(1,4,1,4,'I');rect(10,4,1,4,'I');rect(4,3,4,1,'L');}
            }else if(air){
                if(era==2){
                    rect(3,9,24,4,'a');rect(2,12,4,4,'R');rect(25,6,1,10,'d');
                    rect(10,5,1,12,'d');rect(18,5,1,12,'d');
                    rect(6,4,16,2,'o');rect(5,16,18,2,'s');rect(14,12,5,2,'B');
                }else{
                    for(int x=3;x<31;x++){
                        int span=era==3?(x<10?8-x/2:x<24?(24-x)*2/3:0):
                            era==4?(x<7?3:x<28?(28-x)*9/21:0):
                            (x<10?2:x<17?x-7:x<29?(29-x)*3/4:0);
                        rect(x,10-span,1,span*2+1,x<10?'H':paint);
                        if(span>2) rect(x,10+span,1,1,'P');
                    }
                    rect(2,8,23,5,paint);rect(2,8,21,1,'H');rect(5,11,20,1,'I');
                    rect(18,10,6,2,'D');rect(20,11,3,1,'L');
                    rect(1,8,3,1,light);rect(1,12,3,1,light);
                    if(era>=4) {rect(9,6,9,1,'F');rect(9,14,9,1,'F');}
                    if(era==5) {rect(9,3,7,2,'I');rect(9,16,7,2,'I');rect(6,5,12,1,'L');rect(6,15,12,1,'L');}
                }
            }else if(early){
                rect(1,4,11,5,paint);rect(2,8,10,1,'o');rect(6,9,3,4,'g');
                rect(6,12,4,2,'s');rect(8,11,1,1,'a');rect(10,10,13,1,'d');
                rect(11,5,11,2,'a');rect(15,4,7,5,era<0?'r':'S');rect(20,7,3,5,'a');rect(22,9,3,2,'a');
                rect(16,1,1,4,'d');rect(21,1,1,4,'d');
                if(era==0){rect(0,8,6,4,'S');rect(0,12,7,1,'s');rect(1,9,2,5,'R');rect(1,13,5,2,'R');rect(2,5,8,2,'S');}
                rect(4,1,5,5,'n');rect(5,2,3,3,'o');rect(6,3,1,1,'d');
            }else if(era==1){
                rect(1,3,15,2,'a');rect(8,6,14,3,'g');rect(20,7,5,3,'d');
                rect(6,1,7,7,'d');rect(7,2,5,5,'o');rect(9,4,1,1,'n');
            }else{
                rect(3,1,18,4,'D');rect(2,2,20,2,'D');
                for(int x=4;x<21;x+=4) rect(x,2,2,2,era==5?'L':'V');
                rect(1,5,22,3,paint);rect(3,8,17,1,'I');rect(7,9,10,3,paint);
                rect(9,12,6,1,'s');rect(13,10,13,1,'d');rect(7,10,3,1,light);
                if(era==2){rect(4,8,5,4,'d');rect(3,4,18,2,'S');rect(6,11,7,2,'g');rect(8,13,3,2,'M');}
                if(era==3){rect(6,9,13,2,'V');rect(11,12,5,1,'M');rect(5,11,1,5,'M');rect(3,6,6,1,'S');}
                if(era>=4){rect(15,11,11,1,'F');rect(4,6,15,1,'H');rect(5,6,8,1,'L');}
                if(era==4){rect(6,12,18,1,'I');rect(6,13,4,2,'H');}
                if(era==5){rect(2,1,20,2,'.');rect(2,8,4,2,'Q');rect(17,8,5,2,'Q');rect(5,3,13,1,'L');}
            }
            return Array.ConvertAll(pix,r=>new string(r));
        }
    }
}
