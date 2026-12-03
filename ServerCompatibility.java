package knox;
import java.lang.instrument.*;
import java.nio.charset.StandardCharsets;
import java.security.ProtectionDomain;

/** Compatibility for ZombieBuddy 2.3.4's canonical instead of binary nested-class name.
 * Original signed JAR stays intact. No approval/policy code is modified. */
public final class ServerCompatibility {
    public static void premain(String args, Instrumentation instrumentation) {
        instrumentation.addTransformer(new ClassFileTransformer() {
            public byte[] transform(ClassLoader loader,String name,Class<?> type,ProtectionDomain domain,byte[] bytes) {
                if (!"me/zed_0xff/zombie_buddy/Utils".equals(name)) return null;
                byte[] fixed = fix(bytes);
                if (fixed != null) System.out.println("[Knox] ZombieBuddy nested-class compatibility applied.");
                return fixed;
            }
        });
    }
    static byte[] fix(byte[] bytes) {
        byte[] oldName="zombie.Lua.LuaManager.GlobalObject".getBytes(StandardCharsets.UTF_8);
        byte[] newName="zombie.Lua.LuaManager$GlobalObject".getBytes(StandardCharsets.UTF_8);
        byte[] result=null;
        try {
            int count=((bytes[8]&255)<<8)|(bytes[9]&255), offset=10;
            for(int i=1;i<count;i++) {
                int tag=bytes[offset++]&255;
                switch(tag) {
                    case 1:
                        int len=((bytes[offset]&255)<<8)|(bytes[offset+1]&255); offset+=2;
                        boolean same=len==oldName.length;
                        for(int j=0;same && j<len;j++) same=bytes[offset+j]==oldName[j];
                        if(same) { if(result==null) result=bytes.clone(); System.arraycopy(newName,0,result,offset,len); }
                        offset+=len; break;
                    case 3: case 4: case 9: case 10: case 11: case 12: case 17: case 18: offset+=4; break;
                    case 5: case 6: offset+=8; i++; break;
                    case 7: case 8: case 16: case 19: case 20: offset+=2; break;
                    case 15: offset+=3; break;
                    default: throw new IllegalArgumentException("Unsupported constant-pool tag "+tag);
                }
            }
            return result;
        } catch(RuntimeException error) { throw new IllegalStateException("Knox compatibility could not read ZombieBuddy Utils",error); }
    }
}
