use std::ffi::c_void;
use std::panic::{catch_unwind, AssertUnwindSafe};
use std::sync::Mutex;

use image::DynamicImage;
use windows::core::{implement, Error, Interface, Result, GUID, HRESULT};
use windows::Win32::Foundation::{BOOL, CLASS_E_CLASSNOTAVAILABLE, E_FAIL, S_FALSE};
use windows::Win32::Graphics::Gdi::{
    CreateDIBSection, BITMAPINFO, BITMAPINFOHEADER, BI_RGB, DIB_RGB_COLORS, HBITMAP,
};
use windows::Win32::System::Com::{
    IClassFactory, IClassFactory_Impl, IStream, STATFLAG_NONAME, STATSTG,
};
use windows::Win32::UI::Shell::PropertiesSystem::{
    IInitializeWithStream, IInitializeWithStream_Impl,
};
use windows::Win32::UI::Shell::{
    IThumbnailProvider, IThumbnailProvider_Impl, WTSAT_ARGB, WTS_ALPHATYPE,
};

// COM CLSID: {8A4F9C21-6B3D-4E1A-9F82-123456789ABC}
const CLSID_MY_THUMBS: GUID = GUID::from_u128(0x8a4f9c21_6b3d_4e1a_9f82_123456789abc);
const MAX_FILE_SIZE: usize = 128 * 1024 * 1024;

#[implement(IInitializeWithStream, IThumbnailProvider)]
struct ThumbProvider {
    stream_bytes: Mutex<Option<Vec<u8>>>,
}

impl ThumbProvider {
    fn new() -> Self {
        Self {
            stream_bytes: Mutex::new(None),
        }
    }
}

fn decode_image(data: &[u8]) -> Option<DynamicImage> {
    if data.len() >= 4 && &data[0..4] == b"8BPS" {
        if let Ok(psd_file) = psd::Psd::from_bytes(data) {
            let rgba = psd_file.rgba();
            if let Some(buf) = image::RgbaImage::from_raw(psd_file.width(), psd_file.height(), rgba)
            {
                return Some(DynamicImage::ImageRgba8(buf));
            }
        }
        return None;
    }
    image::load_from_memory(data).ok()
}

impl IInitializeWithStream_Impl for ThumbProvider_Impl {
    fn Initialize(&self, pstream: Option<&IStream>, _grfmode: u32) -> Result<()> {
        let stream = pstream.ok_or_else(|| Error::from(E_FAIL))?;
        unsafe {
            let mut stat = STATSTG::default();
            stream.Stat(&mut stat, STATFLAG_NONAME)?;
            let size = stat.cbSize as usize;

            if size == 0 || size > MAX_FILE_SIZE {
                return Err(Error::from(E_FAIL));
            }

            let mut buf = vec![0u8; size];
            let mut total_read = 0usize;
            while total_read < size {
                let mut chunk_read = 0u32;
                let remaining = (size - total_read).min(u32::MAX as usize) as u32;
                let hr = stream.Read(
                    buf[total_read..].as_mut_ptr() as *mut c_void,
                    remaining,
                    Some(&mut chunk_read as *mut u32),
                );
                if hr.is_err() || chunk_read == 0 {
                    break;
                }
                total_read += chunk_read as usize;
            }
            buf.truncate(total_read);

            if buf.is_empty() {
                return Err(Error::from(E_FAIL));
            }

            if let Ok(mut guard) = self.stream_bytes.lock() {
                *guard = Some(buf);
            }
        }
        Ok(())
    }
}

impl IThumbnailProvider_Impl for ThumbProvider_Impl {
    fn GetThumbnail(
        &self,
        cx: u32,
        phbmp: *mut HBITMAP,
        pdwalpha: *mut WTS_ALPHATYPE,
    ) -> Result<()> {
        if phbmp.is_null() || pdwalpha.is_null() || cx == 0 {
            return Err(Error::from(E_FAIL));
        }

        let data = self
            .stream_bytes
            .lock()
            .ok()
            .and_then(|g| g.clone())
            .ok_or_else(|| Error::from(E_FAIL))?;

        let thumb_res = catch_unwind(AssertUnwindSafe(|| {
            let img = decode_image(&data)?;
            Some(img.thumbnail(cx, cx).to_rgba8())
        }));

        let thumb = match thumb_res {
            Ok(Some(t)) => t,
            _ => return Err(Error::from(E_FAIL)),
        };

        let (w, h) = thumb.dimensions();
        if w == 0 || h == 0 {
            return Err(Error::from(E_FAIL));
        }

        let bmi = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: w as i32,
                biHeight: -(h as i32),
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB.0,
                ..Default::default()
            },
            ..Default::default()
        };

        unsafe {
            let mut bits: *mut c_void = std::ptr::null_mut();
            let hbmp = CreateDIBSection(None, &bmi, DIB_RGB_COLORS, &mut bits, None, 0)?;

            if bits.is_null() {
                return Err(Error::from(E_FAIL));
            }

            let dst = std::slice::from_raw_parts_mut(bits as *mut u8, (w * h * 4) as usize);
            for (src_px, dst_px) in thumb.pixels().zip(dst.chunks_exact_mut(4)) {
                let a = src_px[3] as u16;
                dst_px[0] = ((src_px[2] as u16 * a) / 255) as u8; // B
                dst_px[1] = ((src_px[1] as u16 * a) / 255) as u8; // G
                dst_px[2] = ((src_px[0] as u16 * a) / 255) as u8; // R
                dst_px[3] = src_px[3];                            // A
            }

            *phbmp = hbmp;
            *pdwalpha = WTSAT_ARGB;
        }
        Ok(())
    }
}

#[implement(IClassFactory)]
struct ThumbClassFactory;

impl IClassFactory_Impl for ThumbClassFactory_Impl {
    fn CreateInstance(
        &self,
        punkouter: Option<&windows::core::IUnknown>,
        riid: *const GUID,
        ppvobject: *mut *mut c_void,
    ) -> Result<()> {
        if punkouter.is_some() {
            return Err(Error::from(E_FAIL));
        }
        let provider: IThumbnailProvider = ThumbProvider::new().into();
        unsafe { provider.query(riid, ppvobject).ok() }
    }

    fn LockServer(&self, _flock: BOOL) -> Result<()> {
        Ok(())
    }
}

#[no_mangle]
pub unsafe extern "system" fn DllGetClassObject(
    rclsid: *const GUID,
    riid: *const GUID,
    ppv: *mut *mut c_void,
) -> HRESULT {
    if rclsid.is_null() || riid.is_null() || ppv.is_null() {
        return E_FAIL;
    }
    if *rclsid != CLSID_MY_THUMBS {
        return CLASS_E_CLASSNOTAVAILABLE;
    }
    let factory: IClassFactory = ThumbClassFactory.into();
    factory.query(riid, ppv)
}

#[no_mangle]
pub extern "system" fn DllCanUnloadNow() -> HRESULT {
    S_FALSE
}
