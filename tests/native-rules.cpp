// Synthetic input tests. No system hooks, network, notification or clipboard access.
#include "native-toast-zh.wh.cpp"
#include <cstdio>
using namespace ZhToast;
int main(){
    WCHAR file[MAX_PATH]{};
    GetSystemDirectoryW(file,ARRAYSIZE(file));wcscat_s(file,L"\\NotificationIntelligencePlatform.dll");
    auto h=LoadLibraryExW(file,nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
    if(!h || !isSupported(h,file)){puts("This Windows component does not match. Skipping native tests.");return 2;}
    prefix=(Predicate)((BYTE*)h+134140);
    postfix=(Predicate)((BYTE*)h+133464);
    originalSearch=(Search)((BYTE*)h+129116);
    verificationWord=vocabulary(h);
    if(!verificationWord){puts("Vocabulary not matched");return 3;}
    int ok=0,bad=0;
    auto lookupTest=[&](View sentence,View term,bool gated,bool direct,bool wanted){
        test.store(gated);
        auto key=direct && term==L"verification"?verificationWord:term.data();
        size_t pos=lookup(sentence.data(),sentence.size(),0x804231ULL,key,term.size());
        if((pos!=View::npos)==wanted)++ok;else{printf("failed term %d\n",ok+bad);++bad;}
    };
    lookupTest(L"系统通知测试\n【本机模拟】您的验证码是 045690。",L"verification",true,true,true);
    lookupTest(L"系统通知测试\n您的验证码是 045690。",L"verification",true,true,false);
    lookupTest(L"系统通知测试\n您的验证码是 045690。",L"verification",false,true,true);
    lookupTest(L"系统通知测试\n您的验证码是 045690。",L"verification",false,false,false);
    lookupTest(L"系统通知测试\n您的验证码是 045690。",L"authentication",false,true,false);
    lookupTest(L"【本机模拟】订单 045690 已发货。",L"verification",true,true,false);
    lookupTest(L"your verification code is 045690.",L"verification",true,true,true);
    lookupTest(L"your verification code is 045690.",L"verification",false,false,true);
    lookupTest(L"045690 是您的验证码",L"verification",false,true,true);
    lookupTest(L"短信验证码：０４５６９０。",L"verification",false,true,true);
    auto run=[&](View v,bool post,bool gated,bool expectedChange,bool expectMatch){
        test.store(gated);
        NativeSentence arg{};arg.data=v.data();arg.size=v.size();arg.capacity=(v.size()<8?8:v.size());
        NativeSentence out{};
        Scratch a;
        bool change=translate(v,post,gated,a);
        void* ret=post?bridge<true>(&out,&arg):bridge<false>(&out,&arg);
        bool match=out.size==6 && out.capacity==7 && !wmemcmp(out.small,L"045690",6);
        if(change==expectedChange && match==expectMatch && (expectMatch || out.size==0) && ret==&out)++ok;
        else {printf("failed %d: translated %d, matched %d, length %zu, capacity %zu, return %d\n",ok+bad,change,match,out.size,out.capacity,ret==&out);++bad;}
    };
    run(L"【本机模拟】您的验证码是 045690。",false,true,true,true);
    run(L"您的验证码是 045690。",false,true,false,false);
    run(L"您的验证码是 045690。",false,false,true,true);
    run(L"【本机模拟】订单 045690 已发货。",false,true,false,false);
    run(L"【本机模拟】验证码已失效，请联系 045690",false,true,false,false);
    run(L"【本机模拟】验证码：０４５６９０，5分钟内有效。",false,true,true,true);
    run(L"【本机模拟】动态口令为045690，五分钟内有效。",false,true,true,true);
    run(L"验证码：045690",false,false,true,true);
    run(L"045690 是您的验证码",true,false,true,true);
    run(L"【本机模拟】短信验证码 045690",false,true,true,true);
    run(L"【本机模拟】您的验证码是 045690。订单编号 012345。",false,true,false,false);
    run(L"您的验证码是 2026-12-26",false,false,false,false);
    run(L"your verification code is 045690.",false,false,false,true);
    run(L"确认订单 045690。",false,false,false,false);
    run(L"验证码：12345678901。",false,false,false,false);
    run(L"验证码：045690元",false,false,false,false);
    run(L"【本机模拟】您的验证码是 045690。",true,true,false,false);
    run(L"本次校验码为045690，请勿转发。",false,false,true,true);
    run(L"【本机模拟】您的验证码是 045690。",false,false,true,true);
    run(L"验证码：045690，验证码：934201",false,false,false,false);
    auto classify=[&](View sample,bool gated,bool expected){
        test.store(gated);
        bool chosen=false;
        auto bounds=(const NativeSentence* const*)((BYTE*)h+0x33110);
        for(auto term=bounds[0];term<bounds[1];++term){
            const wchar_t* word=term->capacity<8?term->small:term->data;
            if(lookup(sample.data(),sample.size(),SIZE_MAX,word,term->size)!=View::npos){chosen=true;break;}
        }
        NativeSentence input{},output{};
        input.data=sample.data();input.size=sample.size();input.capacity=sample.size()+2;
        if(chosen){
            bridge<true>(&output,&input);
            if(output.size==0)bridge<false>(&output,&input);
        }
        bool match=output.size==6 && output.capacity==7 && !wmemcmp(output.small,L"045690",6);
        if(expected==match && (match || !output.size))++ok;
        else{printf("failed chain %d\n",ok+bad);++bad;}
    };
    classify(L"系统通知测试\n【本机模拟】您的验证码是 045690。",true,true);
    classify(L"系统通知测试\n您的验证码是 045690。",true,false);
    classify(L"系统通知测试\n您的验证码是 045690。",false,true);
    classify(L"系统通知测试\n【本机模拟】订单 045690 已发货。",true,false);
    classify(L"系统通知测试\n【本机模拟】验证码：０４５６９０，5分钟内有效。",true,true);
    classify(L"系统通知测试\n您的验证码已过期，请联系 045690。",false,false);
    classify(L"sign in\nyour verification code is 045690.",false,true);
    classify(L"系统通知测试\n本次动态口令为045690，切勿透露。",false,true);
    printf("%d passed, %d failed\n",ok,bad);
    FreeLibrary(h);return bad>0;
}
