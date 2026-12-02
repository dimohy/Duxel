using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Duxel.Vulkan;

internal unsafe sealed class KhrSurface(Vk vk, Instance instance)
{
    private readonly delegate* unmanaged<Instance, SurfaceKHR, AllocationCallbacks*, void> _destroySurface =
        (delegate* unmanaged<Instance, SurfaceKHR, AllocationCallbacks*, void>)vk.GetInstanceProcAddr(instance, "vkDestroySurfaceKHR");
    private readonly delegate* unmanaged<PhysicalDevice, SurfaceKHR, SurfaceCapabilitiesKHR*, Result> _getSurfaceCapabilities =
        (delegate* unmanaged<PhysicalDevice, SurfaceKHR, SurfaceCapabilitiesKHR*, Result>)vk.GetInstanceProcAddr(instance, "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
    private readonly delegate* unmanaged<PhysicalDevice, PhysicalDeviceSurfaceInfo2KHR*, SurfaceCapabilities2KHR*, Result> _getSurfaceCapabilities2 =
        (delegate* unmanaged<PhysicalDevice, PhysicalDeviceSurfaceInfo2KHR*, SurfaceCapabilities2KHR*, Result>)vk.GetInstanceProcAddr(instance,"vkGetPhysicalDeviceSurfaceCapabilities2KHR");
    private readonly delegate* unmanaged<PhysicalDevice, SurfaceKHR, uint*, SurfaceFormatKHR*, Result> _getSurfaceFormats =
        (delegate* unmanaged<PhysicalDevice, SurfaceKHR, uint*, SurfaceFormatKHR*, Result>)vk.GetInstanceProcAddr(instance, "vkGetPhysicalDeviceSurfaceFormatsKHR");
    private readonly delegate* unmanaged<PhysicalDevice, SurfaceKHR, uint*, PresentModeKHR*, Result> _getSurfacePresentModes =
        (delegate* unmanaged<PhysicalDevice, SurfaceKHR, uint*, PresentModeKHR*, Result>)vk.GetInstanceProcAddr(instance, "vkGetPhysicalDeviceSurfacePresentModesKHR");
    private readonly delegate* unmanaged<PhysicalDevice, uint, SurfaceKHR, Bool32*, Result> _getSurfaceSupport =
        (delegate* unmanaged<PhysicalDevice, uint, SurfaceKHR, Bool32*, Result>)vk.GetInstanceProcAddr(instance, "vkGetPhysicalDeviceSurfaceSupportKHR");

    public static bool TryCreate(Vk vk, Instance instance, out KhrSurface extension)
    {
        var surface = new KhrSurface(vk, instance);
        if (surface._destroySurface == null || surface._getSurfaceCapabilities == null
            || surface._getSurfaceFormats == null || surface._getSurfacePresentModes == null
            || surface._getSurfaceSupport == null)
        {
            extension = null!;
            return false;
        }

        extension = surface;
        return true;
    }

    public void DestroySurface(Instance targetInstance, SurfaceKHR surface, AllocationCallbacks* allocator) => _destroySurface(targetInstance, surface, allocator);
    public Result GetPhysicalDeviceSurfaceCapabilities(PhysicalDevice physicalDevice, SurfaceKHR surface, SurfaceCapabilitiesKHR* capabilities) => _getSurfaceCapabilities(physicalDevice, surface, capabilities);
    public Result GetPhysicalDeviceSurfaceCapabilities2(PhysicalDevice physicalDevice,PhysicalDeviceSurfaceInfo2KHR* info,SurfaceCapabilities2KHR* capabilities)
    {
        if(_getSurfaceCapabilities2==null)throw new InvalidOperationException("Enabled surface capabilities2 entry point is absent.");
        return _getSurfaceCapabilities2(physicalDevice,info,capabilities);
    }
    public Result GetPhysicalDeviceSurfaceFormats(PhysicalDevice physicalDevice, SurfaceKHR surface, uint* count, SurfaceFormatKHR* formats) => _getSurfaceFormats(physicalDevice, surface, count, formats);
    public Result GetPhysicalDeviceSurfacePresentModes(PhysicalDevice physicalDevice, SurfaceKHR surface, uint* count, PresentModeKHR* presentModes) => _getSurfacePresentModes(physicalDevice, surface, count, presentModes);
    public Result GetPhysicalDeviceSurfaceSupport(PhysicalDevice physicalDevice, uint queueFamilyIndex, SurfaceKHR surface, Bool32* supported) => _getSurfaceSupport(physicalDevice, queueFamilyIndex, surface, supported);
}

internal unsafe sealed class KhrSwapchain(Vk vk, Device device)
{
    private readonly delegate* unmanaged<Device, SwapchainCreateInfoKHR*, AllocationCallbacks*, SwapchainKHR*, Result> _createSwapchain =
        (delegate* unmanaged<Device, SwapchainCreateInfoKHR*, AllocationCallbacks*, SwapchainKHR*, Result>)vk.GetDeviceProcAddr(device, "vkCreateSwapchainKHR");
    private readonly delegate* unmanaged<Device, SwapchainKHR, AllocationCallbacks*, void> _destroySwapchain =
        (delegate* unmanaged<Device, SwapchainKHR, AllocationCallbacks*, void>)vk.GetDeviceProcAddr(device, "vkDestroySwapchainKHR");
    private readonly delegate* unmanaged<Device, SwapchainKHR, ulong, Semaphore, Fence, uint*, Result> _acquireNextImage =
        (delegate* unmanaged<Device, SwapchainKHR, ulong, Semaphore, Fence, uint*, Result>)vk.GetDeviceProcAddr(device, "vkAcquireNextImageKHR");
    private readonly delegate* unmanaged<Device, SwapchainKHR, uint*, Image*, Result> _getSwapchainImages =
        (delegate* unmanaged<Device, SwapchainKHR, uint*, Image*, Result>)vk.GetDeviceProcAddr(device, "vkGetSwapchainImagesKHR");
    private readonly delegate* unmanaged<Queue, PresentInfoKHR*, Result> _queuePresent =
        (delegate* unmanaged<Queue, PresentInfoKHR*, Result>)vk.GetDeviceProcAddr(device, "vkQueuePresentKHR");

    public static bool TryCreate(Vk vk, Device device, out KhrSwapchain extension)
    {
        var swapchain = new KhrSwapchain(vk, device);
        if (swapchain._createSwapchain == null || swapchain._destroySwapchain == null
            || swapchain._acquireNextImage == null || swapchain._getSwapchainImages == null
            || swapchain._queuePresent == null)
        {
            extension = null!;
            return false;
        }

        extension = swapchain;
        return true;
    }

    public Result CreateSwapchain(Device targetDevice, SwapchainCreateInfoKHR* createInfo, AllocationCallbacks* allocator, SwapchainKHR* swapchain) => _createSwapchain(targetDevice, createInfo, allocator, swapchain);
    public void DestroySwapchain(Device targetDevice, SwapchainKHR swapchain, AllocationCallbacks* allocator) => _destroySwapchain(targetDevice, swapchain, allocator);
    public Result AcquireNextImage(Device targetDevice, SwapchainKHR swapchain, ulong timeout, Semaphore semaphore, Fence fence, uint* imageIndex) => _acquireNextImage(targetDevice, swapchain, timeout, semaphore, fence, imageIndex);
    public Result GetSwapchainImages(Device targetDevice, SwapchainKHR swapchain, uint* imageCount, Image* images) => _getSwapchainImages(targetDevice, swapchain, imageCount, images);
    public Result QueuePresent(Queue queue, PresentInfoKHR* presentInfo) => _queuePresent(queue, presentInfo);
}

internal unsafe sealed class VulkanDynamicRendering(Vk vk, Device device, bool core)
{
    private readonly delegate* unmanaged<CommandBuffer, RenderingInfo*, void> _cmdBeginRendering =
        (delegate* unmanaged<CommandBuffer, RenderingInfo*, void>)vk.GetDeviceProcAddr(device, core ? "vkCmdBeginRendering" : "vkCmdBeginRenderingKHR");
    private readonly delegate* unmanaged<CommandBuffer, void> _cmdEndRendering =
        (delegate* unmanaged<CommandBuffer, void>)vk.GetDeviceProcAddr(device, core ? "vkCmdEndRendering" : "vkCmdEndRenderingKHR");

    public static bool TryCreate(Vk vk, Device device, bool core, out VulkanDynamicRendering extension)
    {
        var rendering = new VulkanDynamicRendering(vk, device, core);
        if (rendering._cmdBeginRendering == null || rendering._cmdEndRendering == null)
        {
            extension = null!;
            return false;
        }

        extension = rendering;
        return true;
    }

    public void CmdBeginRendering(CommandBuffer commandBuffer, RenderingInfo* renderingInfo) => _cmdBeginRendering(commandBuffer, renderingInfo);
    public void CmdEndRendering(CommandBuffer commandBuffer) => _cmdEndRendering(commandBuffer);
}

internal unsafe sealed class ExtDebugUtils(Vk vk, Instance instance)
{
    private readonly delegate* unmanaged<Instance, DebugUtilsMessengerCreateInfoEXT*, AllocationCallbacks*, DebugUtilsMessengerEXT*, Result> _createDebugUtilsMessenger =
        (delegate* unmanaged<Instance, DebugUtilsMessengerCreateInfoEXT*, AllocationCallbacks*, DebugUtilsMessengerEXT*, Result>)vk.GetInstanceProcAddr(instance, "vkCreateDebugUtilsMessengerEXT");
    private readonly delegate* unmanaged<Instance, DebugUtilsMessengerEXT, AllocationCallbacks*, void> _destroyDebugUtilsMessenger =
        (delegate* unmanaged<Instance, DebugUtilsMessengerEXT, AllocationCallbacks*, void>)vk.GetInstanceProcAddr(instance, "vkDestroyDebugUtilsMessengerEXT");

    public static bool TryCreate(Vk vk, Instance instance, out ExtDebugUtils extension)
    {
        if (!vk.IsInstanceExtensionPresent("VK_EXT_debug_utils"))
        {
            extension = null!;
            return false;
        }

        extension = new ExtDebugUtils(vk, instance);
        return true;
    }

    public Result CreateDebugUtilsMessenger(Instance targetInstance, DebugUtilsMessengerCreateInfoEXT* createInfo, AllocationCallbacks* allocator, DebugUtilsMessengerEXT* messenger) => _createDebugUtilsMessenger(targetInstance, createInfo, allocator, messenger);
    public void DestroyDebugUtilsMessenger(Instance targetInstance, DebugUtilsMessengerEXT messenger, AllocationCallbacks* allocator) => _destroyDebugUtilsMessenger(targetInstance, messenger, allocator);
}
