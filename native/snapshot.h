#pragma once
// Test-only PNG capture. Reads our own back buffer before Present.
static void capture(ID3D11Device* device,ID3D11DeviceContext* context,IDXGISwapChain1* chain,const wchar_t* name){
    using Microsoft::WRL::ComPtr;
    ComPtr<ID3D11Texture2D> source,staging;
    check(chain->GetBuffer(0,IID_PPV_ARGS(&source)));
    D3D11_TEXTURE2D_DESC desc{};
    source->GetDesc(&desc);
    desc.Usage=D3D11_USAGE_STAGING;desc.BindFlags=0;
    desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;desc.MiscFlags=0;
    check(device->CreateTexture2D(&desc,nullptr,&staging));
    context->CopyResource(staging.Get(),source.Get());
    ComPtr<IWICImagingFactory> factory;
    check(CoCreateInstance(CLSID_WICImagingFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory)));
    ComPtr<IWICStream> stream;
    check(factory->CreateStream(&stream));check(stream->InitializeFromFilename(name,GENERIC_WRITE));
    ComPtr<IWICBitmapEncoder> encoder;
    check(factory->CreateEncoder(GUID_ContainerFormatPng,nullptr,&encoder));
    check(encoder->Initialize(stream.Get(),WICBitmapEncoderNoCache));
    ComPtr<IWICBitmapFrameEncode> frame;
    check(encoder->CreateNewFrame(&frame,nullptr));check(frame->Initialize(nullptr));
    check(frame->SetSize(desc.Width,desc.Height));
    auto format=GUID_WICPixelFormat32bppBGRA;
    check(frame->SetPixelFormat(&format));
    D3D11_MAPPED_SUBRESOURCE map{};
    check(context->Map(staging.Get(),0,D3D11_MAP_READ,0,&map));
    auto hr=frame->WritePixels(desc.Height,map.RowPitch,map.RowPitch*desc.Height,(BYTE*)map.pData);
    context->Unmap(staging.Get(),0);
    check(hr);check(frame->Commit());check(encoder->Commit());
}
