// Offline camera for the painted films. C++17, Windows desktop OpenGL and WIC.
// stdout contains only raw RGB frames, in display order, ready for the encoder.
#define NOMINMAX
#include <windows.h>
#include <gl/GL.h>
#include <wincodec.h>
#include <wrl/client.h>
#include <io.h>
#include <fcntl.h>
#include <array>
#include <iostream>
#include <fstream>
#include <stdexcept>
#include <sstream>
#include <vector>
#include <string>
using Microsoft::WRL::ComPtr;
#pragma comment(lib,"windowscodecs.lib")
#pragma comment(lib,"ole32.lib")
#pragma comment(lib,"opengl32.lib")
#pragma comment(lib,"user32.lib")
#pragma comment(lib,"gdi32.lib")
void check(HRESULT hr){ if(FAILED(hr)) throw std::runtime_error("Image loading failed "+std::to_string(hr)); }
template<class T> T entry(const char *name){
    PROC p=wglGetProcAddress(name);
    if(!p) throw std::runtime_error(std::string("GL entry missing: ")+name);
    return reinterpret_cast<T>(p);
}
#define FN(ret,name,...) auto name=entry<ret (APIENTRY*)(__VA_ARGS__)>(#name)
using GLchar=char;
static std::string read(const char *file) {
    std::ifstream src(file);
    if(!src)throw std::runtime_error(std::string("Cannot read ")+file);
    std::ostringstream buf;buf<<src.rdbuf();return buf.str();
}
int main(int argc,char**argv) try {
    if(argc<4) throw std::runtime_error("Pass the width, first frame and last frame (zero based).");
    const int w=std::stoi(argv[1]),h=w*804/1920;
    const int start=std::stoi(argv[2]),stop=std::stoi(argv[3]);
    const bool custom=argc>6 && std::string(argv[5])=="--plates";
    if(w<160 || w>7680 || start< -168 || stop>(custom?86400:455) || stop<start)throw std::runtime_error("Invalid range");
    const int shutter=argc>4?std::stoi(argv[4]):1;
    if(shutter<1 || shutter>32)throw std::runtime_error("Use 1 to 32 shutter samples");
    _setmode(_fileno(stdout), _O_BINARY);
    check(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
    ComPtr<IWICImagingFactory> factory;
    check(CoCreateInstance(CLSID_WICImagingFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory)));
    // The window is never shown. Both passes target offscreen framebuffers.
    HWND wnd=CreateWindowExW(0,L"STATIC",L"",WS_POPUP,0,0,8,8,nullptr,nullptr,GetModuleHandle(nullptr),nullptr);
    if(!wnd)throw std::runtime_error("No window handle");
    HDC dc=GetDC(wnd);
    PIXELFORMATDESCRIPTOR fmt={};fmt.nSize=sizeof(fmt);fmt.nVersion=1;
    fmt.dwFlags=PFD_DRAW_TO_WINDOW|PFD_SUPPORT_OPENGL|PFD_DOUBLEBUFFER;
    fmt.iPixelType=PFD_TYPE_RGBA;fmt.cColorBits=32;
    if(!SetPixelFormat(dc,ChoosePixelFormat(dc,&fmt),&fmt))throw std::runtime_error("Pixel format");
    HGLRC gl=wglCreateContext(dc);
    if(!gl||!wglMakeCurrent(dc,gl))throw std::runtime_error("No OpenGL context");
    std::cerr<<glGetString(GL_RENDERER)<<" / "<<glGetString(GL_VERSION)<<"\n";
    FN(void,glActiveTexture,GLenum);
    FN(void,glBlendColor,GLfloat,GLfloat,GLfloat,GLfloat);
    FN(void,glGenerateMipmap,GLenum);
    FN(GLuint,glCreateShader,GLenum);
    FN(void,glShaderSource,GLuint,GLsizei,const GLchar* const*,const GLint*);
    FN(void,glCompileShader,GLuint);
    FN(void,glGetShaderiv,GLuint,GLenum,GLint*);
    FN(void,glGetShaderInfoLog,GLuint,GLsizei,GLsizei*,GLchar*);
    FN(GLuint,glCreateProgram);
    FN(void,glAttachShader,GLuint,GLuint);
    FN(void,glLinkProgram,GLuint);
    FN(void,glGetProgramiv,GLuint,GLenum,GLint*);
    FN(void,glGetProgramInfoLog,GLuint,GLsizei,GLsizei*,GLchar*);
    FN(void,glUseProgram,GLuint);
    FN(GLint,glGetUniformLocation,GLuint,const GLchar*);
    FN(void,glUniform1i,GLint,GLint);
    FN(void,glUniform1f,GLint,GLfloat);
    FN(void,glUniform2f,GLint,GLfloat,GLfloat);
    FN(void,glGenFramebuffers,GLsizei,GLuint*);
    FN(void,glBindFramebuffer,GLenum,GLuint);
    FN(void,glFramebufferTexture2D,GLenum,GLenum,GLenum,GLuint,GLint);
    FN(GLenum,glCheckFramebufferStatus,GLenum);
    auto compile=[&](const std::string& src,GLenum kind){
        auto id=glCreateShader(kind);
        auto str=src.c_str();glShaderSource(id,1,&str,nullptr);glCompileShader(id);
        GLint ok=0;glGetShaderiv(id,0x8B81,&ok);
        if(!ok){char err[8192]={};glGetShaderInfoLog(id,sizeof(err),nullptr,err);throw std::runtime_error(err);}
        return id;
    };
    auto vertex=compile("#version 330 compatibility\nvoid main(){gl_Position=gl_Vertex;}",0x8B31);
    auto program=[&](const char *file){
        auto id=glCreateProgram();glAttachShader(id,vertex);glAttachShader(id,compile(read(file),0x8B30));
        glLinkProgram(id);GLint ok=0;glGetProgramiv(id,0x8B82,&ok);
        if(!ok){char err[8192]={};glGetProgramInfoLog(id,sizeof(err),nullptr,err);throw std::runtime_error(err);}
        glUseProgram(id);glUniform2f(glGetUniformLocation(id,"res"),float(w),float(h));return id;
    };
    auto layers=program(custom?"Scene.frag":"Vigil.frag");
    std::vector<std::string> names={"Chapel","Chair","Horse","Father","Winters","Candles","Thorn"};
    if(custom) names.assign(argv+6,argv+argc);
    const int count=int(names.size());
    GLint units=0;glGetIntegerv(0x8872,&units);
    if(count+2>units)throw std::runtime_error("Too many plates");
    auto newTexture=[&](int slot,GLint wrap){
        GLuint id;glGenTextures(1,&id);glActiveTexture(0x84C0+slot);
        glBindTexture(GL_TEXTURE_2D,id);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,wrap);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,wrap);
        return id;
    };
    for(int i=0;i<count;i++){
        std::string file=std::string(names[i])+".png";
        std::wstring wide(file.begin(),file.end());
        ComPtr<IWICBitmapDecoder> dec; ComPtr<IWICBitmapFrameDecode> layer;ComPtr<IWICFormatConverter> pixels;
        check(factory->CreateDecoderFromFilename(wide.c_str(),nullptr,GENERIC_READ,WICDecodeMetadataCacheOnDemand,&dec));
        check(dec->GetFrame(0,&layer));check(factory->CreateFormatConverter(&pixels));
        check(pixels->Initialize(layer.Get(),GUID_WICPixelFormat32bppPRGBA,WICBitmapDitherTypeNone,nullptr,0,WICBitmapPaletteTypeCustom));
        UINT ww=0,hh=0;check(pixels->GetSize(&ww,&hh));
        std::vector<unsigned char> data(ww*hh*4);
        check(pixels->CopyPixels(nullptr,ww*4,UINT(data.size()),data.data()));
        newTexture(i,i==0?0x812F:0x812D);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,ww,hh,0,GL_RGBA,GL_UNSIGNED_BYTE,data.data());
        glGenerateMipmap(GL_TEXTURE_2D);
        const auto stem=names[i].substr(names[i].find_last_of("/\\")+1);
        glUniform1i(glGetUniformLocation(layers,stem.c_str()),i);
    }
    // The alternate edit adds seven seconds of pre-roll, retaining the original cue times.
    glUniform1i(glGetUniformLocation(layers,"narrated"),start<0);
    auto glass=program("Lens.frag");
    glUniform1i(glGetUniformLocation(glass,"narrated"),start<0);
    glUniform1i(glGetUniformLocation(glass,"whisper"),argc>5 && std::string(argv[5])=="--whisper");
    glUniform1i(glGetUniformLocation(glass,"scan"),count);
    GLuint fb[2];glGenFramebuffers(2,fb);
    GLuint lensTexture=0;
    for(int i=0;i<2;i++){
        GLuint tex=newTexture(count+i,0x812F);
        if(!i)lensTexture=tex;
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,i?GL_LINEAR:GL_LINEAR_MIPMAP_LINEAR);
        glTexImage2D(GL_TEXTURE_2D,0,i?0x8058:0x881A,w,h,0,GL_RGBA,GL_FLOAT,nullptr);
        glBindFramebuffer(0x8D40,fb[i]);glFramebufferTexture2D(0x8D40,0x8CE0,GL_TEXTURE_2D,tex,0);
        if(glCheckFramebufferStatus(0x8D40)!=0x8CD5)throw std::runtime_error("Framebuffer incomplete");
    }
    glViewport(0,0,w,h);glPixelStorei(GL_PACK_ALIGNMENT,1);
    std::vector<unsigned char> frame(w*h*3);
    auto pass=[&](GLuint prog,float f){
        glUseProgram(prog);glUniform1f(glGetUniformLocation(prog,"sec"),f/24.0f);
        glBegin(GL_TRIANGLES);glVertex2f(-1,-1);glVertex2f(3,-1);glVertex2f(-1,3);glEnd();
    };
    for(int f=start;f<=stop;f++){
        glBindFramebuffer(0x8D40,fb[0]);
        // Integrate a 180 degree shutter without ever mixing frames across a cut.
        glBlendFunc(0x8003,0x8004); // constant alpha, one minus constant alpha
        for(int s=0;s<shutter;++s){
            if(s==1)glEnable(GL_BLEND);
            glBlendColor(0,0,0,1.f/(1+s));
            pass(layers,f+.5f*(s+.5f)/shutter);
        }
        glDisable(GL_BLEND);
        glBindFramebuffer(0x8D40,fb[1]);glActiveTexture(0x84C0+count);
        glBindTexture(GL_TEXTURE_2D,lensTexture);glGenerateMipmap(GL_TEXTURE_2D);
        pass(glass,float(f));
        glReadPixels(0,0,w,h,GL_RGB,GL_UNSIGNED_BYTE,frame.data());
        if(glGetError())throw std::runtime_error("Readback error");
        if(fwrite(frame.data(),1,frame.size(),stdout)!=frame.size())throw std::runtime_error("Encoder closed the pipe");
        if((f-start)%48==0)std::cerr<<"Frame "<<f<<" / "<<stop<<"\n";
    }
    wglMakeCurrent(nullptr,nullptr);wglDeleteContext(gl);ReleaseDC(wnd,dc);DestroyWindow(wnd);
    factory.Reset();CoUninitialize();
    return 0;
} catch(const std::exception& e) {
    std::cerr<<"Multiplane: "<<e.what()<<"\n";return 1;
}

